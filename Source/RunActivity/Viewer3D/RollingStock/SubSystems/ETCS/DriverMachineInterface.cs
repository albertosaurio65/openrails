// COPYRIGHT 2014 by the Open Rails project.
// 
// This file is part of Open Rails.
// 
// Open Rails is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// Open Rails is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with Open Rails.  If not, see <http://www.gnu.org/licenses/>.

// This file is the responsibility of the 3D & Environment Team. 

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Orts.Formats.Msts;
using Orts.Simulation.RollingStocks;
using Orts.Viewer3D.Popups;
using Orts.Viewer3D.RollingStock.SubSystems.ETCS;
using ORTS.Common;
using ORTS.Scripting.Api.ETCS;
using static Orts.Viewer3D.RollingStock.Subsystems.ETCS.DriverMachineInterface;

namespace Orts.Viewer3D.RollingStock.Subsystems.ETCS
{
    public class DriverMachineInterface
    {
        public readonly MSTSLocomotive Locomotive;
        public readonly Viewer Viewer;
        public IList<DMIWindow> Windows = new List<DMIWindow>();
        float PrevScale = 1;
        public ETCSStatus ETCSStatus { get; private set; }

        bool Active;
        public float Scale { get; private set; }
        public float MipMapScale { get; private set; } = 1;
        public readonly int Height;
        public readonly int Width;

        public readonly ETCSDefaultWindow ETCSDefaultWindow;

        /// <summary>
        /// Convert a speed to the unit used in the display
        /// </summary>
        public readonly Func<float, float> SpeedFromMpS;

        public readonly DriverMachineInterfaceShader Shader;

        // Color RGB values are from ETCS specification
        public static readonly Color ColorGrey = new Color(195, 195, 195);
        public static readonly Color ColorMediumGrey = new Color(150, 150, 150);
        public static readonly Color ColorDarkGrey = new Color(85, 85, 85);
        public static readonly Color ColorYellow = new Color(223, 223, 0);
        public static readonly Color ColorOrange = new Color(234, 145, 0);
        public static readonly Color ColorRed = new Color(191, 0, 2);
        public static readonly Color ColorBackground = new Color(3, 17, 34); // dark blue
        public static readonly Color ColorPASPlight = new Color(41, 74, 107);
        public static readonly Color ColorPASPdark = new Color(33, 49, 74);
        public static readonly Color ColorShadow = new Color(8, 24, 57);

        // Some DMIs use black for the background and white for borders, instead of blue scale
        public readonly bool BlackWhiteTheme = false;

        public Texture2D ColorTexture { get; private set; }

        public bool Blinker2Hz { get; private set; }
        public bool Blinker4Hz { get; private set; }

        public enum DMIMode
        {
            FullSize,
            SpeedArea,
            PlanningArea,
            GaugeOnly
        }
        public DMIMode CurrentDMIMode;

        float BlinkerTime;

        public float CurrentTime => (float)Viewer.Simulator.ClockTime;

        /// <summary>
        /// True if the screen is sensitive
        /// </summary>
        public bool IsTouchScreen = true;
        /// <summary>
        /// Controls the layout of the DMI screen depending.
        /// Must be true if there are physical buttons to control the DMI, even if it is a touch screen.
        /// If false, the screen must be tactile.
        /// </summary>
        public bool IsSoftLayout;
        /// <summary>
        /// Angle of the display in 2D cabs, in radians. It is rotated around its upper left corner.
        /// </summary>
        public float Rotation;
        /// <summary>
        /// Additional angle of the lateral sides, for displays that are not seen from the front
        /// </summary>
        public float Skew;
        public Matrix? DrawTransform { get; private set; }
        public DMIWindow ActiveWindow;
        DMIButton ActiveButton;
        DMIWindow ActiveButtonWindow;
        Point? PressedKeyPosition;

        /// <summary>
        /// Window requested by the TCS that is currently being shown
        /// </summary>
        DMISubwindowDefinition CurrentSubwindowDefinition;
        DMISubwindow CurrentSubwindow;

        public readonly AcknowledgementManager Acknowledgements;

        /// <summary>
        /// In some modes, speed and distance information is only shown if requested by the driver
        /// </summary>
        public bool SpeedInformationToggled
        {
            get
            {
                var status = ETCSStatus;
                return status != null && status.SpeedInformationMode == status.CurrentMode;
            }
            set
            {
                var status = ETCSStatus;
                if (status != null) status.SpeedInformationMode = value ? (Mode?)status.CurrentMode : null;
            }
        }

        /// <summary>
        /// The DMI is divided in two displays, and this is the right one (PlanningArea).
        /// Windows that cover the full screen use both displays. If the left one (SpeedArea) is not visible,
        /// everything is adapted to the right display.
        /// </summary>
        public bool IsSplitScreen => CurrentDMIMode == DMIMode.PlanningArea;

        /// <summary>
        /// Information shared by the displays of the same DMI
        /// </summary>
        class SplitScreenState
        {
            public float? LeftDisplayTime;
            public DMISubwindow RightWindow;
        }
        static readonly ConditionalWeakTable<ETCSStatus, SplitScreenState> SplitScreenStates = new ConditionalWeakTable<ETCSStatus, SplitScreenState>();
        LeftHalfWindow LeftHalfWindow;

        /// <summary>
        /// True if the left display is being shown at the same time
        /// </summary>
        public bool LeftDisplayAvailable
        {
            get
            {
                var status = ETCSStatus;
                if (status == null) return false;
                var time = SplitScreenStates.GetOrCreateValue(status).LeftDisplayTime;
                return time.HasValue && Math.Abs(CurrentTime - time.Value) < 1;
            }
        }
        /// <summary>
        /// Position of area D and the windows that cover the right half of the screen
        /// </summary>
        // Real width of the right area in ETCS specs is 306 px, however in order to have
        // both displays with the same size it is assumed that both have 334 px
        public int RightAreaX => IsSplitScreen ? (334 - 306) / 2 : 334;
        /// <summary>
        /// True if this display includes the areas where the driver acknowledges
        /// </summary>
        bool HasAcknowledgementAreas => CurrentDMIMode == DMIMode.FullSize || CurrentDMIMode == DMIMode.SpeedArea;

        readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        public static readonly Dictionary<DMIMode, (int Width, int Height)> ScreenSizes = new Dictionary<DMIMode, (int, int)>
        {
            { DMIMode.FullSize, (640, 480) },
            { DMIMode.SpeedArea, (334, 480) },
            { DMIMode.PlanningArea, (334, 480) },
            { DMIMode.GaugeOnly, (280, 300) },
        };

        public DriverMachineInterface(MSTSLocomotive locomotive, Viewer viewer, CabViewControl control)
        {
            if (!(control is CVCScreen cvcScreen))
                CurrentDMIMode = DMIMode.GaugeOnly;
            else if (!(cvcScreen.CustomParameters.TryGetValue("mode", out var mode) && Enum.TryParse(mode, ignoreCase: true, out CurrentDMIMode))) 
                CurrentDMIMode = DMIMode.FullSize;

            if (control is CVCScreen && (control as CVCScreen).CustomParameters.TryGetValue("softkeys", out var softKeys) && softKeys == "1")
            {
                if (CurrentDMIMode == DMIMode.FullSize) IsSoftLayout = true;
                else Trace.TraceWarning("Ignored SoftKeys parameter of ETCS display, as it is only available in FullSize mode");
            }

            Width = ScreenSizes[CurrentDMIMode].Width;
            Height = ScreenSizes[CurrentDMIMode].Height;

            SizeTo((float)control.Width, (float)control.Height);

            Viewer = viewer;
            Locomotive = locomotive;
            if (control.Units == CABViewControlUnits.MILES_PER_HOUR) SpeedFromMpS = MpS.ToMpH;
            else SpeedFromMpS = MpS.ToKpH;
            Shader = new DriverMachineInterfaceShader(Viewer.GraphicsDevice);
            Acknowledgements = new AcknowledgementManager(this);

            ActiveWindow = ETCSDefaultWindow = new ETCSDefaultWindow(this, control) { Visible = true };
            AddToLayout(ETCSDefaultWindow, Point.Zero);
        }

        public void ShowSubwindow(DMISubwindow window)
        {
            if (IsSoftLayout) AddToLayout(window, Point.Zero);
            else AddToLayout(window, new Point(window.FullScreen && !IsSplitScreen ? 0 : RightAreaX, 15));
        }
        public void AddToLayout(DMIWindow window, Point position)
        {
            window.Position = position;
            window.Parent = ActiveWindow;
            ActiveWindow = window;
            // The list is being read by the render thread
            Windows = new List<DMIWindow>(Windows) { window };
        }
        /// <summary>
        /// Open or close windows as requested by the TCS
        /// </summary>
        void UpdateSubwindow(ETCSStatus status)
        {
            if (CurrentDMIMode != DMIMode.FullSize && CurrentDMIMode != DMIMode.PlanningArea) return;
            var definition = status.ActiveSubwindow;
            if (ReferenceEquals(definition, CurrentSubwindowDefinition)) return;
            CurrentSubwindowDefinition = definition;
            if (CurrentSubwindow != null)
            {
                ExitWindow(CurrentSubwindow);
                CurrentSubwindow = null;
            }
            switch (definition)
            {
                case DMIMenuWindowDefinition menu:
                    CurrentSubwindow = new MenuWindow(menu, this);
                    break;
                case DMIDataEntryDefinition dataEntry:
                    if (dataEntry.Fields.Count > 0) CurrentSubwindow = new DataEntryWindow(dataEntry, this);
                    break;
                case DMIDataValidationDefinition validation:
                    CurrentSubwindow = new DataValidationWindow(validation, this);
                    break;
                case DMIDataViewDefinition view:
                    CurrentSubwindow = new DataViewWindow(view, this);
                    break;
            }
            if (CurrentSubwindow != null) ShowSubwindow(CurrentSubwindow);
        }
        /// <summary>
        /// Windows that cover the full screen are controlled by the right display. The left one shows the other half.
        /// </summary>
        void UpdateSplitScreen(ETCSStatus status)
        {
            var state = SplitScreenStates.GetOrCreateValue(status);
            if (CurrentDMIMode == DMIMode.PlanningArea) state.RightWindow = CurrentSubwindow;
            if (CurrentDMIMode != DMIMode.SpeedArea) return;

            state.LeftDisplayTime = CurrentTime;
            var rightWindow = status.ActiveSubwindow != null && state.RightWindow != null && state.RightWindow.UsesLeftDisplay ? state.RightWindow : null;
            if (LeftHalfWindow?.RightWindow == rightWindow) return;
            if (LeftHalfWindow != null) ExitWindow(LeftHalfWindow);
            LeftHalfWindow = rightWindow != null ? new LeftHalfWindow(rightWindow, this) : null;
            if (LeftHalfWindow != null) AddToLayout(LeftHalfWindow, new Point(0, 15));
        }
        /// <summary>
        /// Inform the TCS about an action performed by the driver
        /// </summary>
        /// <returns>True if the TCS is able to handle it</returns>
        public bool SendDriverAction(DMIDriverAction action)
        {
            var handler = Locomotive.TrainControlSystem.ETCSStatus?.DriverActionHandler;
            if (handler == null) return false;
            handler(action);
            return true;
        }
        public void SendButtonPressed(DMIButtonDefinition button)
        {
            SendDriverAction(new DMIDriverAction(DMIDriverActionType.Button) { Name = button.Command, Value = button.Argument });
        }
        /// <summary>
        /// The close button of a window has been pressed
        /// </summary>
        public void CloseWindowPressed(DMISubwindow window)
        {
            // The TCS decides which is the next window
            if (!SendDriverAction(new DMIDriverAction(DMIDriverActionType.CloseWindow) { WindowTitle = window.WindowTitle })) ExitWindow(window);
        }
        public Texture2D LoadTexture(string name)
        {
            var key = MipMapScale + "/" + name;
            if (Textures.TryGetValue(key, out var texture)) return texture;
            string path;
            if (MipMapScale == 2)
                path = System.IO.Path.Combine(Viewer.ContentPath, "ETCS", "mipmap-2", name);
            else
                path = System.IO.Path.Combine(Viewer.ContentPath, "ETCS", name);
            texture = SharedTextureManager.LoadInternal(Viewer.RenderProcess.GraphicsDevice, path);
            Textures[key] = texture;
            return texture;
        }
        /// <summary>
        /// Check if a symbol is available
        /// </summary>
        public bool TextureExists(string name)
        {
            return System.IO.File.Exists(System.IO.Path.Combine(Viewer.ContentPath, "ETCS", name));
        }
        public void PrepareFrame(float elapsedSeconds)
        {
            ETCSStatus currentStatus = Locomotive.TrainControlSystem.ETCSStatus;
            ETCSStatus = currentStatus;
            Active = currentStatus != null && currentStatus.DMIActive;
            if (!Active) return;

            BlinkerTime += elapsedSeconds;
            BlinkerTime -= (int)BlinkerTime;
            Blinker2Hz = BlinkerTime < 0.5;
            Blinker4Hz = BlinkerTime < 0.25 || (BlinkerTime > 0.5 && BlinkerTime < 0.75);

            // The request of the driver is only valid until the mode changes
            if (currentStatus.SpeedInformationMode.HasValue && currentStatus.SpeedInformationMode != currentStatus.CurrentMode) currentStatus.SpeedInformationMode = null;
            if (HasAcknowledgementAreas) Acknowledgements.Update(currentStatus);
            UpdateSubwindow(currentStatus);
            UpdateSplitScreen(currentStatus);
            if (IsSoftLayout) UpdatePressedKey(currentStatus);

            foreach (var area in Windows)
            {
                area.PrepareFrame(currentStatus);
            }
        }
        public void SizeTo(float width, float height)
        {
            Scale = width != 0 && height != 0 ? Math.Min(width / Width, height / Height) : 1;

            if (Math.Abs(1f - PrevScale / Scale) > 0.1f)
            {
                PrevScale = Scale;
                if (Scale < 0.5) MipMapScale = 2;
                else MipMapScale = 1;
                foreach (var area in Windows)
                {
                    area.ScaleChanged();
                }
            }
        }

        /// <summary>
        /// Get the rotation and skew of the display around its upper left corner
        /// </summary>
        public Matrix GetOrientation()
        {
            var matrix = Matrix.CreateRotationZ(Rotation);
            matrix.M21 = -(float)Math.Sin(Rotation + Skew);
            matrix.M22 = (float)Math.Cos(Rotation + Skew);
            return matrix;
        }

        public void Draw(SpriteBatch spriteBatch, Point position)
        {
            if (ColorTexture == null)
            {
                ColorTexture = new Texture2D(spriteBatch.GraphicsDevice, 1, 1);
                ColorTexture.SetData(new[] { Color.White });
            }
            if (Rotation == 0 && Skew == 0) DrawTransform = null;
            else DrawTransform = Matrix.CreateTranslation(-position.X, -position.Y, 0) * GetOrientation() * Matrix.CreateTranslation(position.X, position.Y, 0);
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.LinearWrap, null, null, null, DrawTransform); // TODO: Handle brightness via DMI shader
            if (!Active) return;
            foreach (var area in Windows)
            {
                area.Draw(spriteBatch, new Point(position.X + (int)(area.Position.X * Scale), position.Y + (int)(area.Position.Y * Scale)));
            }
        }

        /// <summary>
        /// Buttons that respond to the driver, together with the window they belong to.
        /// If the active window does not cover the whole screen, objects at the left half of the default window
        /// (e.g. acknowledgements) are still available.
        /// </summary>
        IEnumerable<(DMIWindow Window, DMIButton Button)> GetSensitiveButtons()
        {
            foreach (var area in ActiveWindow.SubAreas)
            {
                if (area is DMIButton button && button.Visible) yield return (ActiveWindow, button);
            }
            if (ActiveWindow == ETCSDefaultWindow || ActiveWindow.FullScreen) yield break;
            // If there are physical keys, windows also use the ones below the screen
            int right = IsSoftLayout ? RightAreaX : ActiveWindow.Position.X;
            int bottom = IsSoftLayout ? DMISoftKeys.F(1).Y : Height;
            foreach (var area in ETCSDefaultWindow.SubAreas)
            {
                if (area is DMIButton button && button.Visible && button.Position.X + button.Width <= right && button.Position.Y + button.Height <= bottom) yield return (ETCSDefaultWindow, button);
            }
        }
        /// <summary>
        /// Get the button at some position of the screen, if any. If there are several buttons, enabled ones are preferred.
        /// </summary>
        public (DMIWindow Window, DMIButton Button) GetButtonAt(int x, int y)
        {
            (DMIWindow, DMIButton) disabled = (null, null);
            foreach (var (window, button) in GetSensitiveButtons())
            {
                if (!button.SensitiveArea(window.Position).Contains(x, y)) continue;
                if (button.Enabled) return (window, button);
                if (disabled.Item2 == null) disabled = (window, button);
            }
            return disabled;
        }

        public void HandleMouseInput(bool pressed, int x, int y)
        {
            DMIButton pressedButton = null;
            if (ActiveButton != null)
            {
                if (!ActiveButton.Enabled || !Windows.Contains(ActiveButtonWindow))
                {
                    ActiveButton.Pressed = false;
                    ActiveButton = null;
                }
                else if (ActiveButton.SensitiveArea(ActiveButtonWindow.Position).Contains(x, y))
                {
                    if (ActiveButton.UpType)
                    {
                        if (ActiveButton.DelayType && ActiveButton.FirstPressed + 2 > CurrentTime)
                        {
                            ActiveButton.Pressed = ((int)((CurrentTime - ActiveButton.FirstPressed) * 4)) % 2 == 0;
                        }
                        else
                        {
                            ActiveButton.Pressed = true;
                            if (!pressed)
                            {
                                pressedButton = ActiveButton;
                            }
                        }
                    }
                    else
                    {
                        ActiveButton.Pressed = false;
                        if (ActiveButton.FirstPressed + 1.5 < CurrentTime)
                        {
                            if (ActiveButton.LastPressed + 0.3 < CurrentTime)
                            {
                                pressedButton = ActiveButton;
                                Viewer.ViewerSounds.HandleEvent(Orts.Common.Event.DriverMachineInterfaceClick);
                                ActiveButton.Pressed = true;
                                ActiveButton.LastPressed = CurrentTime;
                            }
                        }
                    }
                }
                else
                {
                    ActiveButton.FirstPressed = CurrentTime;
                    ActiveButton.Pressed = false;
                }
            }
            else if (pressed)
            {
                var (window, button) = GetButtonAt(x, y);
                if (button != null && button.Enabled)
                {
                    ActiveButton = button;
                    ActiveButtonWindow = window;
                    Viewer.ViewerSounds.HandleEvent(Orts.Common.Event.DriverMachineInterfaceClick);
                    ActiveButton.Pressed = true;
                    ActiveButton.FirstPressed = CurrentTime;
                    if (!button.UpType) pressedButton = ActiveButton;
                }
            }
            if (!pressed && ActiveButton != null)
            {
                ActiveButton.Pressed = false;
                ActiveButton = null;
            }
            pressedButton?.PressedAction?.Invoke();
        }
        /// <summary>
        /// Physical keys have the same effect as pressing the screen next to them
        /// </summary>
        void UpdatePressedKey(ETCSStatus status)
        {
            var position = DMISoftKeys.GetCenter(status.PressedKey);
            if (PressedKeyPosition.HasValue && PressedKeyPosition != position) HandleMouseInput(false, PressedKeyPosition.Value.X, PressedKeyPosition.Value.Y);
            PressedKeyPosition = position;
            if (position.HasValue) HandleMouseInput(true, position.Value.X, position.Value.Y);
        }
        public void ExitWindow(DMIWindow window)
        {
            var windows = new List<DMIWindow>(Windows);
            windows.Remove(window);
            Windows = windows;
            if (window.Parent == null) ActiveWindow = ETCSDefaultWindow;
            else ActiveWindow = window.Parent;
        }
    }
    public class ETCSDefaultWindow : DMIWindow
    {
        CircularSpeedGauge CircularSpeedGauge;
        PlanningWindow PlanningWindow;
        MessageArea MessageArea;
        TargetDistance TargetDistance;
        TTIandLSSMArea TTIandLSSMArea;
        ReleaseSpeedArea ReleaseSpeedArea;
        DrivingInformation DrivingInformation;
        MonitoringInformation MonitoringInformation;
        TrackAheadFreeArea TrackAheadFreeArea;
        MenuBar MenuBar;
        public ETCSDefaultWindow(DriverMachineInterface dmi, CabViewControl control) : base(dmi, dmi.Width, dmi.Height)
        {
            if (dmi.CurrentDMIMode == DMIMode.GaugeOnly)
            {
                var dig = control as CVCDigital;
                CircularSpeedGauge = new CircularSpeedGauge(
                    (int)dig.MaxValue,
                    dig.Units != CABViewControlUnits.MILES_PER_HOUR,
                    dig.Units != CABViewControlUnits.NONE,
                    dig.MaxValue == 240 || dig.MaxValue == 260,
                    (int)dig.MinValue,
                    DMI);
                AddToLayout(CircularSpeedGauge, new Point(0, 0));
                ReleaseSpeedArea = new ReleaseSpeedArea(dmi);
                AddToLayout(ReleaseSpeedArea, new Point(8, 256));
                return;
            }
            if (dmi.CurrentDMIMode != DMIMode.PlanningArea)
            {
                var param = (control as CVCScreen).CustomParameters;
                int maxSpeed = 400;
                if (param.ContainsKey("maxspeed")) int.TryParse(param["maxspeed"], out maxSpeed);
                int maxVisibleSpeed = maxSpeed;
                if (param.ContainsKey("maxvisiblespeed")) int.TryParse(param["maxvisiblespeed"], out maxVisibleSpeed);
                CircularSpeedGauge = new CircularSpeedGauge(
                       maxSpeed,
                       control.Units != CABViewControlUnits.MILES_PER_HOUR,
                       param.ContainsKey("displayunits") && param["displayunits"] == "1",
                       maxSpeed == 240 || maxSpeed == 260,
                       maxVisibleSpeed,
                       dmi
                );
                TTIandLSSMArea = new TTIandLSSMArea(dmi);
                TargetDistance = new TargetDistance(dmi);
                MessageArea = new MessageArea(dmi);
                CircularSpeedGauge.Layer = -1;
                TargetDistance.Layer = -1;
                TTIandLSSMArea.Layer = -1;
                MessageArea.Layer = -1;
                // Position of the areas is specified in chapter 6 of ERA_ERTMS_015560
                int top = DMI.IsSoftLayout ? 0 : 15;
                AddToLayout(CircularSpeedGauge, new Point(54, top));
                AddToLayout(TTIandLSSMArea, new Point(0, top));
                AddToLayout(TargetDistance, new Point(0, top + 54));
                // The center of area B6 is at (26,274) inside area B
                ReleaseSpeedArea = new ReleaseSpeedArea(dmi);
                ReleaseSpeedArea.Layer = -1;
                AddToLayout(ReleaseSpeedArea, new Point(54 + 26 - 18, top + 274 - 18));
                AddToLayout(MessageArea, new Point(54, top + 350));
                AddToLayout(MessageArea.ButtonScrollUp, new Point(54 + 234, top + 350));
                AddToLayout(MessageArea.ButtonScrollDown, new Point(54 + 234, MessageArea.Height / 2 + top + 350));
                DrivingInformation = new DrivingInformation(dmi, this, top);
            }
            if (dmi.CurrentDMIMode != DMIMode.SpeedArea)
            {
                int startPos = dmi.RightAreaX;
                PlanningWindow = new PlanningWindow(dmi);
                AddToLayout(new SymbolArea(246, 300, dmi), new Point(startPos, DMI.IsSoftLayout ? 0 : 15)); // Border of area D
                AddToLayout(PlanningWindow, new Point(startPos, DMI.IsSoftLayout ? 0 : 15));
                AddToLayout(PlanningWindow.ButtonScaleDown, new Point(startPos, DMI.IsSoftLayout ? 0 : 15));
                AddToLayout(PlanningWindow.ButtonScaleUp, new Point(startPos, 285 + (DMI.IsSoftLayout ? 0 : 15)));
                MonitoringInformation = new MonitoringInformation(dmi, this, new Point(startPos, DMI.IsSoftLayout ? 300 : 315));
                TrackAheadFreeArea = new TrackAheadFreeArea(dmi, this, new Point(startPos, 50 + (DMI.IsSoftLayout ? 0 : 15)));
                MenuBar = new MenuBar(dmi);
                foreach (int i in Enumerable.Range(0, MenuBar.Buttons.Count))
                {
                    AddToLayout(MenuBar.Buttons[i], DMI.IsSoftLayout ? DMISoftKeys.F(i + 1) : new Point(startPos + 246, 15 + 50 * i));
                }
            }
            if (DMI.IsSoftLayout) AddSoftKeys(dmi);
            // Has to be the last one, to give priority to any other sensitive area
            DrivingInformation?.AddToggleButton(this, DMI.IsSoftLayout ? 0 : 15);
        }
        void AddSoftKeys(DriverMachineInterface dmi)
        {
            AddToLayout(new DMISoftKey(DrivingInformation.ToggleButton, "DR_01.bmp", "DR_01.bmp", DMISoftKeys.FWidth, DMISoftKeys.FHeight, dmi) { HideIfDisabled = true }, DMISoftKeys.F(7));
            AddToLayout(new DMISoftKey(MonitoringInformation.GeographicalPosition, "DR_03.bmp", "DR_03.bmp", DMISoftKeys.FWidth, DMISoftKeys.FHeight, dmi) { HideIfDisabled = true }, DMISoftKeys.F(8));
            AddToLayout(new DMISoftKey(PlanningWindow.ButtonScaleDown, "NA_08.bmp", "NA_10.bmp", DMISoftKeys.FWidth, DMISoftKeys.FHeight, dmi), DMISoftKeys.F(9));
            AddToLayout(new DMISoftKey(PlanningWindow.ButtonScaleUp, "NA_07.bmp", "NA_09.bmp", DMISoftKeys.FWidth, DMISoftKeys.FHeight, dmi), DMISoftKeys.F(10));
            AddToLayout(new DMISoftKey(MessageArea.ButtonScrollUp, "NA_13.bmp", "NA_15.bmp", DMISoftKeys.HWidth, DMISoftKeys.HHeight, dmi), DMISoftKeys.H(5));
            AddToLayout(new DMISoftKey(MessageArea.ButtonScrollDown, "NA_14.bmp", "NA_16.bmp", DMISoftKeys.HWidth, DMISoftKeys.HHeight, dmi), DMISoftKeys.H(6));
            AddToLayout(new DMIAcknowledgeKey(dmi), DMISoftKeys.H(7));
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            DrivingInformation?.Update(status);
            MonitoringInformation?.Update(status);
            TrackAheadFreeArea?.Update(status);
            MenuBar?.Update(status);
            base.PrepareFrame(status);
        }
    }

    public class DMIArea
    {
        public Point Position;
        public readonly DriverMachineInterface DMI;
        protected Texture2D ColorTexture => DMI.ColorTexture;
        public float Scale => DMI.Scale;
        public readonly int Height;
        public readonly int Width;
        protected List<RectanglePrimitive> Rectangles = new List<RectanglePrimitive>();
        protected List<TextPrimitive> Texts = new List<TextPrimitive>();
        protected List<TexturePrimitive> Textures = new List<TexturePrimitive>();
        public int Layer;
        protected bool FlashingFrame;
        public Color BackgroundColor = Color.Transparent;
        public bool Pressed;
        public bool Visible;
        public class TextPrimitive
        {
            public Point Position;
            public Color Color;
            public WindowTextFont Font;
            public string Text;

            public TextPrimitive(Point position, Color color, string text, WindowTextFont font)
            {
                Position = position;
                Color = color;
                Text = text;
                Font = font;
            }

            public void Draw(SpriteBatch spriteBatch, Point position)
            {
                Font.Draw(spriteBatch, position, Text, Color);
            }
        }
        public struct TexturePrimitive
        {
            public readonly Texture2D Texture;
            public readonly Vector2 Position;
            public TexturePrimitive(Texture2D texture, Vector2 position)
            {
                Texture = texture;
                Position = position;
            }
            public TexturePrimitive(Texture2D texture, float x, float y)
            {
                Texture = texture;
                Position = new Vector2(x, y);
            }
        }
        public struct RectanglePrimitive
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Width;
            public readonly float Height;
            public readonly bool DrawAsInteger;
            public Color Color;
        }
        public DMIArea(DriverMachineInterface dmi)
        {
            DMI = dmi;
        }
        public DMIArea(DriverMachineInterface dmi, int width, int height)
        {
            DMI = dmi;
            Width = width;
            Height = height;
        }
        public virtual void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            if (BackgroundColor != Color.Transparent) DrawRectangle(spriteBatch, drawPosition, 0, 0, Width, Height, BackgroundColor);

            foreach (var r in Rectangles)
            {
                if (r.DrawAsInteger) DrawIntRectangle(spriteBatch, drawPosition, r.X, r.Y, r.Width, r.Height, r.Color);
                else DrawRectangle(spriteBatch, drawPosition, r.X, r.Y, r.Width, r.Height, r.Color);
            }
            foreach(var text in Texts)
            {
                int x = drawPosition.X + (int)Math.Round(text.Position.X * Scale);
                int y = drawPosition.Y + (int)Math.Round(text.Position.Y * Scale);
                text.Draw(spriteBatch, new Point(x, y));
            }
            foreach(var tex in Textures)
            {
                DrawSymbol(spriteBatch, tex.Texture, drawPosition, tex.Position.X, tex.Position.Y);
            }
            if (FlashingFrame && DMI.Blinker4Hz)
            {
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 2, Height, ColorYellow);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 2, 0, 2, Height, ColorYellow);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 2, ColorYellow);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 2, Width, 2, ColorYellow);
            }
            else if (DMI.BlackWhiteTheme)
            {
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, Color.White);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, Color.White);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, Color.White);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, Color.White);
            }
            else if (this is DMIButton && (this as DMIButton).ShowButtonBorder)
            {
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, Color.Black);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorShadow);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, Color.Black);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorShadow);

                if (!Pressed)
                {
                    DrawIntRectangle(spriteBatch, drawPosition, 1, 1, 1, Height - 2, ColorShadow);
                    DrawIntRectangle(spriteBatch, drawPosition, Width - 2, 1, 1, Height - 2, Color.Black);
                    DrawIntRectangle(spriteBatch, drawPosition, 1, 1, Width - 2, 1, ColorShadow);
                    DrawIntRectangle(spriteBatch, drawPosition, 1, Height - 2, Width - 2, 1, Color.Black);
                }
            }
            else if (Layer < 0)
            {
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, Color.Black);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorShadow);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, Color.Black);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorShadow);
            }
        }
        public virtual void PrepareFrame(ETCSStatus status) { }

        public void DrawRectangle(SpriteBatch spriteBatch, Point drawPosition, float x, float y, float width, float height, Color color)
        {
            spriteBatch.Draw(ColorTexture, new Vector2(drawPosition.X + x * Scale, drawPosition.Y + y * Scale), null, color, 0f, Vector2.Zero, new Vector2(width * Scale, height * Scale), SpriteEffects.None, 0);
        }
        public void DrawIntRectangle(SpriteBatch spriteBatch, Point drawPosition, float x, float y, float width, float height, Color color)
        {
            spriteBatch.Draw(ColorTexture, new Rectangle(drawPosition.X + (int)(x * Scale), drawPosition.Y + (int)(y * Scale), Math.Max((int)(width * Scale), 1), Math.Max((int)(height * Scale), 1)), null, color);
        }
        public void DrawSymbol(SpriteBatch spriteBatch, Texture2D texture, Point origin, float x, float y)
        {
            spriteBatch.Draw(texture, new Vector2(origin.X + x * Scale, origin.Y + y * Scale), null, Color.White, 0, Vector2.Zero, Scale * DMI.MipMapScale, SpriteEffects.None, 0);
        }
        /// <summary>
        /// Draw the border of an input field
        /// </summary>
        protected void DrawFieldBorder(SpriteBatch spriteBatch, Point drawPosition)
        {
            DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, ColorMediumGrey);
            DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorMediumGrey);
            DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, ColorMediumGrey);
            DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorMediumGrey);
        }
        /// <summary>
        /// Draw a text given in cells
        /// </summary>
        protected void DrawText(SpriteBatch spriteBatch, Point drawPosition, TextPrimitive text)
        {
            if (text == null || string.IsNullOrEmpty(text.Text)) return;
            text.Draw(spriteBatch, new Point(drawPosition.X + (int)Math.Round(text.Position.X * Scale), drawPosition.Y + (int)Math.Round(text.Position.Y * Scale)));
        }
        /// <summary>
        /// Create a text centered around some point, given in cells
        /// </summary>
        protected TextPrimitive CreateCenteredText(string text, float centerX, float centerY, Color color, WindowTextFont font)
        {
            float width = font.MeasureString(text) / Scale;
            float height = font.Height / Scale;
            return new TextPrimitive(new Point((int)Math.Round(centerX - width / 2), (int)Math.Round(centerY - height / 2)), color, text, font);
        }
        /// <summary>
        /// Create a text whose right side is at some position, and vertically centered, given in cells
        /// </summary>
        protected TextPrimitive CreateRightAlignedText(string text, float right, float centerY, Color color, WindowTextFont font)
        {
            float width = font.MeasureString(text) / Scale;
            float height = font.Height / Scale;
            return new TextPrimitive(new Point((int)Math.Round(right - width), (int)Math.Round(centerY - height / 2)), color, text, font);
        }
        /// <summary>
        /// Divide a text in several lines, so that none of them is wider than the available space (in cells) if possible
        /// </summary>
        protected List<string> GetLines(string text, float maxWidth, WindowTextFont font)
        {
            var lines = new List<string>();
            foreach (var paragraph in text.Split('\n'))
            {
                string line = "";
                foreach (var word in paragraph.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string longer = line == "" ? word : line + " " + word;
                    if (line != "" && font.MeasureString(longer) / Scale > maxWidth)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else line = longer;
                }
                lines.Add(line);
            }
            return lines;
        }
        /// <summary>
        /// Remove line breaks from texts that have to be shown in a single line
        /// </summary>
        public static string GetSingleLine(string text)
        {
            return string.Join(" ", text.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries));
        }
        public WindowTextFont GetFont(float size, bool bold=false)
        {
            return DMI.Viewer.WindowManager.TextManager.GetExact("Arial", GetScaledFontSize(size), bold ? System.Drawing.FontStyle.Bold : System.Drawing.FontStyle.Regular);
        }
        /// <summary>
        /// Get scaled font size, increasing it if result is small
        /// </summary>
        /// <param name="requiredSize"></param>
        /// <returns></returns>
        public float GetScaledFontSize(float requiredSize)
        {
            float size = requiredSize * Scale;
            if (size < 5) return size * 1.2f;
            return size;
        }
        public virtual void ScaleChanged() { }
    }
    public class DMIWindow : DMIArea
    {
        public DMIWindow Parent;
        public List<DMIArea> SubAreas = new List<DMIArea>();
        public bool FullScreen;
        protected DMIWindow(DriverMachineInterface dmi, int width, int height) : base(dmi, width, height)
        {
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            if (!Visible) return;
            base.PrepareFrame(status);
            foreach(var area in SubAreas)
            {
                area.PrepareFrame(status);
            }
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            if (!Visible) return;
            base.Draw(spriteBatch, drawPosition);
            foreach(var area in SubAreas)
            {
                if (area.Visible) area.Draw(spriteBatch, new Point((int)Math.Round(drawPosition.X + area.Position.X * Scale), (int)Math.Round(drawPosition.Y + area.Position.Y * Scale)));
            }
        }
        public void AddToLayout(DMIArea area, Point position)
        {
            area.Position = position;
            area.Visible = true;
            SubAreas.Add(area);
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            foreach (var area in SubAreas)
            {
                area.ScaleChanged();
            }
        }
    }
    public class DMISubwindow : DMIWindow
    {
        public string WindowTitle { get; private set; }
        TextPrimitive WindowTitleText;
        WindowTextFont WindowTitleFont;
        readonly int FontHeightWindowTitle = 12;
        // Height of the empty space above the window
        const int TopMargin = 15;
        Color WindowColor => DMI.BlackWhiteTheme ? Color.Black : ColorBackground;
        protected readonly DMIIconButton CloseButton;
        /// <summary>
        /// Position of the fields and the keyboard inside the window
        /// </summary>
        protected readonly int InputAreaX;
        /// <summary>
        /// Window that should cover both halves of the screen, but only the right one is available
        /// </summary>
        public readonly bool IsSplit;
        /// <summary>
        /// The left half of this window is shown in another display
        /// </summary>
        public readonly bool UsesLeftDisplay;
        protected bool IsSoftLayout => DMI.IsSoftLayout;
        // Size of the buttons to close the window or to change the page
        protected int NavigationButtonWidth => IsSoftLayout ? DMISoftKeys.HWidth : 82;
        protected int NavigationButtonHeight => IsSoftLayout ? DMISoftKeys.HHeight : 50;
        public DMISubwindow(string title, bool fullScreen, DriverMachineInterface dmi) : base(dmi, dmi.IsSoftLayout || fullScreen && !dmi.IsSplitScreen ? 640 : 306, dmi.IsSoftLayout ? 480 : 450)
        {
            WindowTitle = title;
            FullScreen = fullScreen;
            UsesLeftDisplay = fullScreen && dmi.IsSplitScreen && dmi.LeftDisplayAvailable;
            IsSplit = fullScreen && dmi.IsSplitScreen && !UsesLeftDisplay;
            InputAreaX = IsSoftLayout || fullScreen && !dmi.IsSplitScreen ? 334 : 0;
            // The upper part of the window is used by the fields, so the title is located above it
            if (IsSplit) FontHeightWindowTitle = 10;
            CloseButton = new DMIIconButton("NA_11.bmp", "NA_12.bmp", Viewer.Catalog.GetString("Close"), true, () => dmi.CloseWindowPressed(this), NavigationButtonWidth, NavigationButtonHeight, dmi);
            CloseButton.Enabled = true;
            // The left half of the screen is still visible, so the background is drawn separately
            if (!IsSoftLayout || FullScreen) BackgroundColor = WindowColor;
            SetFont();
            AddToLayout(CloseButton, IsSoftLayout ? DMISoftKeys.H(3) : new Point(InputAreaX, 400));
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetFont();
        }
        void SetFont()
        {
            WindowTitleFont = GetFont(FontHeightWindowTitle);
            SetTitle(WindowTitle);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            if (!Visible) return;
            if (IsSoftLayout && !FullScreen)
            {
                int bottom = DMISoftKeys.F(1).Y;
                DrawRectangle(spriteBatch, drawPosition, InputAreaX, 0, Width - InputAreaX, bottom, WindowColor);
                DrawRectangle(spriteBatch, drawPosition, 0, bottom, Width, Height - bottom, WindowColor);
            }
            base.Draw(spriteBatch, drawPosition);
            if (UsesLeftDisplay) return;
            if (IsSplit) DrawRectangle(spriteBatch, drawPosition, 0, -TopMargin, Width, TopMargin, Color.Black);
            else if (FullScreen) DrawRectangle(spriteBatch, drawPosition, 0, 0, 334, 24, Color.Black);
            else DrawRectangle(spriteBatch, drawPosition, InputAreaX, 0, IsSoftLayout ? DMISoftKeys.H(1).X - InputAreaX : 306, 24, Color.Black);
            int x = drawPosition.X + (int)Math.Round(WindowTitleText.Position.X * Scale);
            int y = drawPosition.Y + (int)Math.Round(WindowTitleText.Position.Y * Scale);
            WindowTitleText.Draw(spriteBatch, new Point(x, y));
        }
        /// <summary>
        /// Texts to be shown in the left half of the window when it is in another display
        /// </summary>
        public virtual List<DMIEchoText> GetEchoTexts() => new List<DMIEchoText>();
        public void SetTitle(string s)
        {
            WindowTitle = s;
            string text = GetSingleLine(s);
            int length = (int)(WindowTitleFont.MeasureString(text) / Scale);
            int x = FullScreen && !IsSplit ? (334 - length - 5) : InputAreaX + 5;
            int y = IsSplit ? (int)Math.Round((-TopMargin - WindowTitleFont.Height / Scale) / 2) : (24 - FontHeightWindowTitle) / 2;
            WindowTitleText = new TextPrimitive(new Point(x, y), ColorGrey, text, WindowTitleFont);
        }
    }
    /// <summary>
    /// Text shown in the left half of data entry and data validation windows
    /// </summary>
    public struct DMIEchoText
    {
        public readonly string Label;
        public readonly string Value;
        public readonly Color ValueColor;
        public DMIEchoText(string label, string value, Color valueColor)
        {
            Label = label;
            Value = value;
            ValueColor = valueColor;
        }
    }
    public class DMIButton : DMIArea
    {
        public Rectangle SensitiveArea(Point WindowPosition) => new Rectangle(WindowPosition.X + Position.X - ExtendedSensitiveArea.X, WindowPosition.Y + Position.Y - ExtendedSensitiveArea.Y, Width + ExtendedSensitiveArea.Width + ExtendedSensitiveArea.X, Height + ExtendedSensitiveArea.Height + ExtendedSensitiveArea.Y);
        public Rectangle ExtendedSensitiveArea;
        public Action PressedAction = null;
        public string ConfirmerCaption;
        public readonly string DisplayName;
        public bool Enabled;
        public bool PressedEffect;
        public readonly bool UpType;
        public bool DelayType;
        public bool ShowButtonBorder;
        public float FirstPressed;
        public float LastPressed;
        public DMIButton(string displayName, bool upType, Action pressedAction, int width, int height, DriverMachineInterface dmi, bool showButtonBorder=false) : base(dmi, width, height)
        {
            DisplayName = displayName;
            Enabled = false;
            UpType = upType;
            PressedAction = pressedAction;
            ShowButtonBorder = showButtonBorder;
        }
    }
    public class DMITextButton : DMIButton
    {
        readonly string Caption;
        WindowTextFont CaptionFont;
        int FontHeightButton = 12;
        TextPrimitive[] CaptionText;
        public DMITextButton(string caption, string displayName, bool upType, Action pressedAction, int width, int height, DriverMachineInterface dmi, int fontHeight = 12) :
            base(displayName, upType, pressedAction, width, height, dmi, true)
        {
            Caption = caption;
            ConfirmerCaption = caption;
            FontHeightButton = fontHeight;
            SetFont();
            SetText();
        }
        void SetText()
        {
            var lines = GetLines(Caption, Width, CaptionFont);
            var texts = new TextPrimitive[lines.Count];
            foreach (int i in Enumerable.Range(0, lines.Count))
            {
                int fontWidth = (int)(CaptionFont.MeasureString(lines[i]) / Scale);
                texts[i] = new TextPrimitive(new Point((Width - fontWidth) / 2, (Height - FontHeightButton) / 2 + FontHeightButton * (2 * i - lines.Count + 1)), Color.White, lines[i], CaptionFont);
            }
            CaptionText = texts;
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetFont();
            SetText();
        }
        void SetFont()
        {
            CaptionFont = GetFont(FontHeightButton);
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            base.PrepareFrame(status);
            foreach (var text in CaptionText)
                text.Color = Enabled ? ColorGrey : ColorDarkGrey;
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            foreach (var text in CaptionText)
            {
                int x = drawPosition.X + (int)Math.Round(text.Position.X * Scale);
                int y = drawPosition.Y + (int)Math.Round(text.Position.Y * Scale);
                text.Draw(spriteBatch, new Point(x, y));
            }
        }
    }
    public class DMIIconButton : DMIButton
    {
        readonly string DisabledSymbol;
        readonly string EnabledSymbol;
        TexturePrimitive DisabledTexture;
        TexturePrimitive EnabledTexture;
        public DMIIconButton(string enabledSymbol, string disabledSymbol, string displayName, bool upType , Action pressedAction, int width, int height, DriverMachineInterface dmi) :
            base(displayName, upType, pressedAction, width, height, dmi, true)
        {
            DisabledSymbol = disabledSymbol;
            EnabledSymbol = enabledSymbol;
            SetIcon();
        }
        void SetIcon()
        {
            Texture2D tex1 = DMI.LoadTexture(EnabledSymbol);
            Texture2D tex2 = DMI.LoadTexture(DisabledSymbol);
            EnabledTexture = new TexturePrimitive(tex1, new Vector2((Width - tex1.Width * DMI.MipMapScale) / 2, (Height - tex1.Height * DMI.MipMapScale) / 2));
            DisabledTexture = new TexturePrimitive(tex2, new Vector2((Width - tex2.Width * DMI.MipMapScale) / 2, (Height - tex2.Height * DMI.MipMapScale) / 2));
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetIcon();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            var tex = Enabled ? EnabledTexture : DisabledTexture;
            DrawSymbol(spriteBatch, tex.Texture, drawPosition, tex.Position.X, tex.Position.Y);
        }
    }
    /// <summary>
    /// Layout of the keys when the DMI is controlled using physical buttons.
    /// F1 to F10 are located below the screen, and H1 to H7 at its right side.
    /// </summary>
    public static class DMISoftKeys
    {
        public const int FWidth = 64;
        public const int FHeight = 50;
        public const int HWidth = 40;
        public const int HHeight = 64;
        // H7 is bigger than the others
        public const int H7Height = 82;
        public static Point F(int number) => new Point(FWidth * (number - 1), 430);
        public static Point H(int number) => new Point(600, number == 1 ? 0 : 28 + HHeight * (number - 2));
        /// <summary>
        /// Get the center of a key from its name (e.g. F1)
        /// </summary>
        public static Point? GetCenter(string key)
        {
            if (string.IsNullOrEmpty(key) || !int.TryParse(key.Substring(1), out int number) || number < 1) return null;
            if (key[0] == 'F' && number <= 10) return F(number) + new Point(FWidth / 2, FHeight / 2);
            if (key[0] == 'H' && number <= 7) return H(number) + new Point(HWidth / 2, number == 1 ? 14 : HHeight / 2);
            return null;
        }
    }
    /// <summary>
    /// Key that does the same as other button of the screen
    /// </summary>
    public class DMISoftKey : DMIIconButton
    {
        readonly DMIButton Source;
        public bool HideIfDisabled;
        public DMISoftKey(DMIButton source, string enabledSymbol, string disabledSymbol, int width, int height, DriverMachineInterface dmi) :
            base(enabledSymbol, disabledSymbol, source.DisplayName, source.UpType, () => source.PressedAction?.Invoke(), width, height, dmi)
        {
            Source = source;
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            Enabled = Source.Enabled && Source.Visible;
            Visible = Source.Visible && (Enabled || !HideIfDisabled);
        }
    }
    /// <summary>
    /// Key to acknowledge any request
    /// </summary>
    public class DMIAcknowledgeKey : DMIIconButton
    {
        public DMIAcknowledgeKey(DriverMachineInterface dmi) :
            base("DR_04.bmp", "DR_04.bmp", Viewer.Catalog.GetString("Acknowledge"), true, () => dmi.Acknowledgements.Acknowledge(), DMISoftKeys.HWidth, DMISoftKeys.H7Height, dmi)
        {
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            Enabled = Visible = FlashingFrame = DMI.Acknowledgements.Active != DMIAcknowledgement.None;
            DelayType = DMI.Acknowledgements.IsDelayed(status);
        }
    }
    /// <summary>
    /// Description of a key which only shows a number
    /// </summary>
    public class DMIKeyLabel : DMIArea
    {
        public const int RowHeight = 24;
        const int FontHeight = 12;
        readonly DMIButton Key;
        readonly string Caption;
        TextPrimitive Text;
        public DMIKeyLabel(string number, string caption, DMIButton key, DriverMachineInterface dmi) : base(dmi, 266, RowHeight)
        {
            Key = key;
            Caption = number + " - " + GetSingleLine(caption);
            ScaleChanged();
        }
        public override void ScaleChanged()
        {
            var font = GetFont(FontHeight);
            Text = new TextPrimitive(new Point(15, (int)Math.Round((Height - font.Height / Scale) / 2)), ColorGrey, Caption, font);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            var text = Text;
            text.Color = Key.Enabled ? ColorGrey : ColorDarkGrey;
            DrawText(spriteBatch, drawPosition, text);
        }
    }
    public class DMITextLabel : DMIArea
    {
        readonly string Caption;
        WindowTextFont CaptionFont;
        int FontHeightButton = 12;
        TextPrimitive[] CaptionText;
        public DMITextLabel(string caption, int width, int height, DriverMachineInterface dmi) :
            base(dmi, width, height)
        {
            Caption = caption;
            SetFont();
            SetText();
        }
        void SetText()
        {
            var lines = GetLines(Caption, Width, CaptionFont);
            var texts = new TextPrimitive[lines.Count];
            foreach (int i in Enumerable.Range(0, lines.Count))
            {
                int fontWidth = (int)(CaptionFont.MeasureString(lines[i]) / Scale);
                texts[i] = new TextPrimitive(new Point((Width - fontWidth) / 2, (Height - FontHeightButton) / 2 + FontHeightButton * (2 * i - lines.Count + 1)), ColorGrey, lines[i], CaptionFont);
            }
            CaptionText = texts;
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetFont();
            SetText();
        }
        void SetFont()
        {
            CaptionFont = GetFont(FontHeightButton);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            foreach (var text in CaptionText)
            {
                int x = drawPosition.X + (int)Math.Round(text.Position.X * Scale);
                int y = drawPosition.Y + (int)Math.Round(text.Position.Y * Scale);
                text.Draw(spriteBatch, new Point(x, y));
            }
        }
    }

    public class CircularSpeedGaugeRenderer : CabViewDigitalRenderer
    {
        public DriverMachineInterface DMI;

        [CallOnThread("Loader")]
        public CircularSpeedGaugeRenderer(Viewer viewer, MSTSLocomotive locomotive, CVCDigital control, CabShader shader)
            : base(viewer, locomotive, control, shader)
        {
            // Height is adjusted to keep compatibility
            DMI = new DriverMachineInterface(locomotive, viewer, control);
        }
        public override void PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime)
        {
            base.PrepareFrame(frame, elapsedTime);
            DMI.SizeTo(DrawPosition.Width, DrawPosition.Height);
            DMI.ETCSDefaultWindow.BackgroundColor = Color.Transparent;
            DMI.PrepareFrame(elapsedTime.ClockSeconds);
        }
        public override void Draw(GraphicsDevice graphicsDevice)
        {
            DMI.Draw(ControlView.SpriteBatch, new Point(DrawPosition.X, DrawPosition.Y));
            ControlView.SpriteBatch.End();
            ControlView.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, null, DepthStencilState.Default, null, Shader);
        }

        public Rectangle DestinationRectangleGet()
        {
            return DrawPosition;
        }
        public bool isMouseControl()
        {
            return true;
        }
    }
    public class DriverMachineInterfaceRenderer : CabViewControlRenderer, ICabViewMouseControlRenderer
    {
        DriverMachineInterface DMI;
        bool Zoomed = false;
        protected Rectangle DrawPosition;
        bool IsTexture3D;

        [CallOnThread("Loader")]
        public DriverMachineInterfaceRenderer(Viewer viewer, MSTSLocomotive locomotive, CVCScreen control, CabShader shader)
            : base(viewer, locomotive, control, shader)
        {
            Position.X = (float)Control.PositionX;
            Position.Y = (float)Control.PositionY;
            if ((int)Control.Height == 102 && (int)Control.Width == 136)
            {
                // Hack for ETR400 cab, which was built with a bugged size calculation of digital displays
                Control.Height *= 0.75f;
                Control.Width *= 0.75f;
            }
            DMI = new DriverMachineInterface(locomotive, viewer, control);
        }

        /// <summary>
        /// Add a cab control to the default window
        /// </summary>
        /// <returns>False if its position is outside the area shown in this display</returns>
        public bool AddIcon(CabViewDiscreteRenderer icon, Rectangle position)
        {
            if (DMI.CurrentDMIMode == DMIMode.PlanningArea) position.X -= 334 - DMI.RightAreaX;
            if (!new Rectangle(0, 0, DMI.Width, DMI.Height).Contains(position)) return false;
            DMI.ETCSDefaultWindow.AddToLayout(new CabIconArea(icon, position.Width, position.Height, DMI), position.Location);
            return true;
        }

        public override void PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime)
        {
            if (!IsPowered && Control.HideIfDisabled)
                return;

            if (!IsTexture3D)
            {
                base.PrepareFrame(frame, elapsedTime);
                var xScale = (float)Viewer.CabWidthPixels / 640;
                var yScale = (float)Viewer.CabHeightPixels / 480;
                DrawPosition.X = (int)(Position.X * xScale) - Viewer.CabXOffsetPixels + Viewer.CabXLetterboxPixels;
                DrawPosition.Y = (int)(Position.Y * yScale) + Viewer.CabYOffsetPixels + Viewer.CabYLetterboxPixels;
                DrawPosition.Width = (int)(Control.Width * xScale);
                DrawPosition.Height = (int)(Control.Height * yScale);
                if (Zoomed)
                {
                    DrawPosition.Width = DMI.Width;
                    DrawPosition.Height = DMI.Height;
                    DMI.SizeTo(DrawPosition.Width, DrawPosition.Height);
                    DrawPosition.X -= DMI.Width / 2;
                    DrawPosition.Y -= DMI.Height / 2;
                    DMI.Rotation = 0;
                    DMI.Skew = 0;
                    DMI.ETCSDefaultWindow.BackgroundColor = ColorBackground;
                }
                else
                {
                    DMI.SizeTo(DrawPosition.Width, DrawPosition.Height);
                    DMI.Rotation = (Control as CVCScreen).Rotation;
                    DMI.Skew = (Control as CVCScreen).Skew;
                    DMI.ETCSDefaultWindow.BackgroundColor = Color.Transparent;
                }
            }
            DMI.PrepareFrame(elapsedTime.ClockSeconds);
        }

        /// <summary>
        /// Position of the mouse inside the display
        /// </summary>
        Point GetMousePosition()
        {
            var position = new Vector2(UserInput.MouseX - DrawPosition.X, UserInput.MouseY - DrawPosition.Y);
            if (DMI.Rotation != 0 || DMI.Skew != 0) position = Vector2.Transform(position, Matrix.Invert(DMI.GetOrientation()));
            return new Point((int)(position.X / DMI.Scale), (int)(position.Y / DMI.Scale));
        }

        public bool IsMouseWithin()
        {
            var mouse = GetMousePosition();
            if (UserInput.IsMouseRightButtonPressed && new Rectangle(0, 0, DMI.Width, DMI.Height).Contains(mouse)) Zoomed = !Zoomed;
            var button = DMI.GetButtonAt(mouse.X, mouse.Y).Button;
            return button != null && button.Enabled;
        }

        public void HandleUserInput()
        {
            var mouse = GetMousePosition();
            DMI.HandleMouseInput(UserInput.IsMouseLeftButtonDown, mouse.X, mouse.Y);
        }

        public string GetControlName()
        {
            var mouse = GetMousePosition();
            return DMI.GetButtonAt(mouse.X, mouse.Y).Button?.DisplayName ?? "";
        }
        public string ControlLabel => GetControlName();

        public void SetTexture3D()
        {
            IsTexture3D = true;
            Control.Width = DMI.Width;
            Control.Height = DMI.Height;
            DMI.SizeTo(DMI.Width, DMI.Height);
        }

        public override void Draw(GraphicsDevice graphicsDevice)
        {
            DMI.Draw(ControlView.SpriteBatch, new Point(DrawPosition.X, DrawPosition.Y));
            ControlView.SpriteBatch.End();
            ControlView.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, null, DepthStencilState.Default, null, Shader);
        }
        public Rectangle DestinationRectangleGet()
        {
            return DrawPosition;
        }
        public bool isMouseControl()
        {
            return true;
        }
    }

    public class ThreeDimCabScreen// : ICabViewMouseControlRenderer
    {
        PoseableShape TrainCarShape;
        Matrix XNAMatrix;
        Viewer Viewer;
        public CabViewControlRenderer CVFR;
        public ThreeDimCabScreen(Viewer viewer, int iMatrix, PoseableShape trainCarShape, CabViewControlRenderer c)
        {
            CVFR = c;
            Viewer = viewer;
            TrainCarShape = trainCarShape;
            XNAMatrix = TrainCarShape.SharedShape.Matrices[iMatrix];
        }

        public void PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime)
        {
            if (!CVFR.IsPowered && CVFR.Control.HideIfDisabled)
                return;

            CVFR.PrepareFrame(frame, elapsedTime);
        }
    }
}
