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

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Orts.Viewer3D.Popups;
using Orts.Viewer3D.RollingStock.Subsystems.ETCS;
using ORTS.Common;
using ORTS.Scripting.Api.ETCS;
using System;
using System.Collections.Generic;
using System.Linq;
using static Orts.Viewer3D.RollingStock.Subsystems.ETCS.DriverMachineInterface;

namespace Orts.Viewer3D.RollingStock.SubSystems.ETCS
{
    // Areas and symbols are specified in ERA_ERTMS_015560 version 4.0.0 (ETCS DRIVER MACHINE INTERFACE), chapters 6, 8 and 13

    /// <summary>
    /// Requests that need to be acknowledged by the driver
    /// </summary>
    public enum DMIAcknowledgement
    {
        None,
        Mode,
        Level,
        Brake,
        Message
    }

    /// <summary>
    /// Only one acknowledgement can be requested to the driver at the same time.
    /// This class decides which one, in order of arrival.
    /// </summary>
    public class AcknowledgementManager
    {
        // Minimum time between two requests
        const float DelayS = 1;

        readonly DriverMachineInterface DMI;
        readonly List<DMIAcknowledgement> Pending = new List<DMIAcknowledgement>();
        float LastAcknowledgementTime = float.MinValue;
        bool PreviousButtonPressed;
        float ButtonPressedTime;

        /// <summary>
        /// What to do when the driver acknowledges each kind of request using the physical button
        /// </summary>
        public readonly Dictionary<DMIAcknowledgement, Action> Actions = new Dictionary<DMIAcknowledgement, Action>();

        /// <summary>
        /// Object that is currently requesting an acknowledgement
        /// </summary>
        public DMIAcknowledgement Active { get; private set; }

        public AcknowledgementManager(DriverMachineInterface dmi)
        {
            DMI = dmi;
        }
        public void Update(ETCSStatus status)
        {
            SetRequested(DMIAcknowledgement.Mode, status.ModeToAcknowledge.HasValue);
            SetRequested(DMIAcknowledgement.Level, status.AnnouncedLevel.HasValue && status.LevelAcknowledgeable);
            SetRequested(DMIAcknowledgement.Brake, status.BrakeAcknowledgeable);
            SetRequested(DMIAcknowledgement.Message, status.TextMessageAreaShown && status.TextMessages.Any(m => m.Acknowledgeable));
            if (!status.AcknowledgementAllowed) Active = DMIAcknowledgement.None;
            else if (Active == DMIAcknowledgement.None && Pending.Count > 0 && (LastAcknowledgementTime + DelayS < DMI.CurrentTime || LastAcknowledgementTime > DMI.CurrentTime))
                Active = Pending[0];
            UpdateButton(status);
            status.AcknowledgementRequested = Active != DMIAcknowledgement.None;
        }
        void UpdateButton(ETCSStatus status)
        {
            bool pressed = status.AcknowledgementButtonPressed;
            if (pressed && !PreviousButtonPressed) ButtonPressedTime = DMI.CurrentTime;
            if (!pressed && PreviousButtonPressed)
            {
                if (!IsDelayed(status) || ButtonPressedTime + 2 <= DMI.CurrentTime) Acknowledge();
            }
            PreviousButtonPressed = pressed;
        }
        /// <summary>
        /// The acknowledgement for SR mode requires to press the button for 2 seconds
        /// </summary>
        public bool IsDelayed(ETCSStatus status)
        {
            return Active == DMIAcknowledgement.Mode && status.ModeToAcknowledge == Mode.SR;
        }
        public void Acknowledge()
        {
            if (Actions.TryGetValue(Active, out var action)) action();
        }
        void SetRequested(DMIAcknowledgement type, bool requested)
        {
            if (!requested)
            {
                if (Pending.Contains(type)) Finished(type);
            }
            else if (!Pending.Contains(type)) Pending.Add(type);
        }
        /// <summary>
        /// The object has been acknowledged, or it is no longer necessary
        /// </summary>
        public void Finished(DMIAcknowledgement type)
        {
            Pending.Remove(type);
            if (Active != type) return;
            Active = DMIAcknowledgement.None;
            LastAcknowledgementTime = DMI.CurrentTime;
        }
    }

    /// <summary>
    /// Area that shows a centered symbol, or nothing at all. It is sensitive if there is something to be acknowledged.
    /// </summary>
    public class SymbolArea : DMIButton
    {
        sealed class CenteredSymbol
        {
            public readonly Texture2D Texture;
            public readonly float X;
            public readonly float Y;
            public CenteredSymbol(Texture2D texture, float x, float y)
            {
                Texture = texture;
                X = x;
                Y = y;
            }
        }
        string SymbolName;
        CenteredSymbol Symbol;
        public bool FieldBorder;
        public SymbolArea(int width, int height, DriverMachineInterface dmi, int layer = -1) : base("", true, null, width, height, dmi)
        {
            Layer = layer;
        }
        public SymbolArea(string displayName, int width, int height, DriverMachineInterface dmi, int layer = -1) : base(displayName, true, null, width, height, dmi)
        {
            Layer = layer;
        }
        public void SetSymbol(string name)
        {
            if (name == SymbolName) return;
            SymbolName = name;
            LoadSymbol();
        }
        void LoadSymbol()
        {
            if (SymbolName == null)
            {
                Symbol = null;
                return;
            }
            var texture = DMI.LoadTexture(SymbolName);
            Symbol = new CenteredSymbol(texture, (Width - texture.Width * DMI.MipMapScale) / 2, (Height - texture.Height * DMI.MipMapScale) / 2);
        }
        public void SetAcknowledgeable(bool acknowledgeable)
        {
            Enabled = acknowledgeable;
            FlashingFrame = acknowledgeable;
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            LoadSymbol();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            if (FieldBorder) DrawFieldBorder(spriteBatch, drawPosition);
            var symbol = Symbol;
            if (symbol != null) DrawSymbol(spriteBatch, symbol.Texture, drawPosition, symbol.X, symbol.Y);
        }
    }

    /// <summary>
    /// Area B6, digital value of the release speed
    /// </summary>
    public class ReleaseSpeedArea : DMIArea
    {
        const float FontHeight = 17;
        WindowTextFont Font;
        TextPrimitive Text;
        string CurrentText = "";
        public ReleaseSpeedArea(DriverMachineInterface dmi) : base(dmi, 36, 36)
        {
            ScaleChanged();
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            string text = "";
            bool modeAllowed = status.CurrentMode == Mode.FS || status.CurrentMode == Mode.LS || status.CurrentMode == Mode.OS && DMI.SpeedInformationToggled;
            if (modeAllowed && status.SpeedAreaShown && status.CurrentMonitor != Monitor.CeilingSpeed && status.ReleaseSpeedMpS > 0)
            {
                text = ((int)Math.Round(DMI.SpeedFromMpS(status.ReleaseSpeedMpS.Value))).ToString();
            }
            if (text == CurrentText) return;
            CurrentText = text;
            SetText();
        }
        void SetText()
        {
            Text = CurrentText == "" ? null : CreateCenteredText(CurrentText, Width / 2f, Height / 2f, ColorGrey, Font);
        }
        public override void ScaleChanged()
        {
            Font = GetFont(FontHeight);
            SetText();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            DrawText(spriteBatch, drawPosition, Text);
        }
    }

    /// <summary>
    /// Areas A4, B3, B4, B5, B7, C and E1 to E4: mode, level, track conditions, brake intervention, acknowledgements...
    /// </summary>
    public class DrivingInformation
    {
        readonly DriverMachineInterface DMI;
        readonly SymbolArea Adhesion; // A4
        readonly SymbolArea[] TrackConditions = new SymbolArea[3]; // B3, B4, B5
        readonly int[] ShownTrackConditions = new int[3];
        readonly SymbolArea ModeArea; // B7
        readonly SymbolArea Announcement; // C1
        readonly SymbolArea Reversing; // C6
        readonly SymbolArea Override; // C7
        readonly SymbolArea LevelArea; // C8
        readonly SymbolArea Brake; // C9
        readonly SymbolArea Radio; // E1
        public readonly DMIButton ToggleButton;

        public DrivingInformation(DriverMachineInterface dmi, DMIWindow window, int top)
        {
            DMI = dmi;

            window.AddToLayout(Adhesion = new SymbolArea(54, 25, dmi), new Point(0, top + 275));

            // Center of B4 is (140,274) inside area B, B3 and B5 are adjacent. Center of B7 is (254,274)
            for (int i = 0; i < 3; i++)
            {
                window.AddToLayout(TrackConditions[i] = new SymbolArea(36, 36, dmi, -2), new Point(54 + 140 - 18 + 36 * (i - 1), top + 274 - 18));
            }
            window.AddToLayout(ModeArea = new SymbolArea(36, 36, dmi, -2), new Point(54 + 254 - 18, top + 274 - 18));

            var c = top + 300;
            window.AddToLayout(LevelArea = new SymbolArea(54, 25, dmi), new Point(0, c));
            window.AddToLayout(Brake = new SymbolArea(Viewer.Catalog.GetString("Acknowledge"), 54, 25, dmi), new Point(0, c + 25));
            window.AddToLayout(new SymbolArea(3 * 37, 50, dmi), new Point(54, c)); // C2, C3 and C4
            window.AddToLayout(Announcement = new SymbolArea(Viewer.Catalog.GetString("Acknowledge"), 58, 50, dmi), new Point(165, c));
            window.AddToLayout(new SymbolArea(37, 50, dmi), new Point(223, c)); // C5
            window.AddToLayout(Reversing = new SymbolArea(37, 50, dmi), new Point(260, c));
            window.AddToLayout(Override = new SymbolArea(37, 50, dmi), new Point(297, c));

            var e = top + 350;
            window.AddToLayout(Radio = new SymbolArea(54, 25, dmi), new Point(0, e));
            window.AddToLayout(new SymbolArea(54, 25, dmi), new Point(0, e + 25)); // E2
            window.AddToLayout(new SymbolArea(54, dmi.IsSoftLayout ? 30 : 25, dmi), new Point(0, e + 50)); // E3
            if (!dmi.IsSoftLayout) window.AddToLayout(new SymbolArea(54, 25, dmi), new Point(0, e + 75)); // E4

            // Sensitive area is extended to C8 and E1
            Brake.ExtendedSensitiveArea = new Rectangle(0, 25, 0, 25);
            Brake.PressedAction = () => Acknowledge(DMIAcknowledgement.Brake, DMIDriverActionType.AcknowledgeBrake);
            Announcement.PressedAction = () =>
            {
                if (DMI.Acknowledgements.Active == DMIAcknowledgement.Mode) Acknowledge(DMIAcknowledgement.Mode, DMIDriverActionType.AcknowledgeMode);
                else if (DMI.Acknowledgements.Active == DMIAcknowledgement.Level) Acknowledge(DMIAcknowledgement.Level, DMIDriverActionType.AcknowledgeLevel);
            };

            dmi.Acknowledgements.Actions[DMIAcknowledgement.Mode] = Announcement.PressedAction;
            dmi.Acknowledgements.Actions[DMIAcknowledgement.Level] = Announcement.PressedAction;
            dmi.Acknowledgements.Actions[DMIAcknowledgement.Brake] = Brake.PressedAction;

            ToggleButton = new DMIButton(Viewer.Catalog.GetString("Toggle speed information"), true, () => DMI.SpeedInformationToggled = !DMI.SpeedInformationToggled, 334, 300, dmi);
        }
        /// <summary>
        /// Areas A and B are sensitive in some modes, to toggle on and off speed information
        /// </summary>
        public void AddToggleButton(DMIWindow window, int top)
        {
            window.AddToLayout(ToggleButton, new Point(0, top));
        }
        void Acknowledge(DMIAcknowledgement type, DMIDriverActionType action)
        {
            DMI.SendDriverAction(new DMIDriverAction(action));
            DMI.Acknowledgements.Finished(type);
        }
        public void Update(ETCSStatus status)
        {
            ModeArea.SetSymbol(GetModeSymbol(status.CurrentMode));
            LevelArea.SetSymbol(GetLevelSymbol(status));
            Adhesion.SetSymbol(status.SlipperyRail ? "ST_02.bmp" : null);
            Reversing.SetSymbol(status.ReversingPermitted ? "ST_06.bmp" : null);
            Override.SetSymbol(status.OverrideActive ? "MO_03.bmp" : null);
            Radio.SetSymbol(status.RadioStatus == RadioConnectionStatus.Up ? "ST_03.bmp" : (status.RadioStatus == RadioConnectionStatus.Lost ? "ST_04.bmp" : null));
            Brake.SetSymbol(status.BrakeCommanded ? "ST_01.bmp" : null);
            Brake.SetAcknowledgeable(DMI.Acknowledgements.Active == DMIAcknowledgement.Brake);
            UpdateAnnouncement(status);
            UpdateTrackConditions(status.ActiveTrackConditions);
            ToggleButton.Enabled = status.CurrentMode == Mode.OS || status.CurrentMode == Mode.SR || status.CurrentMode == Mode.SH;
        }
        void UpdateAnnouncement(ETCSStatus status)
        {
            string symbol = null;
            var active = DMI.Acknowledgements.Active;
            bool modeAcknowledgement = active == DMIAcknowledgement.Mode && status.ModeToAcknowledge.HasValue;
            bool levelAcknowledgement = active == DMIAcknowledgement.Level && status.AnnouncedLevel.HasValue;
            if (modeAcknowledgement) symbol = GetModeAcknowledgementSymbol(status.ModeToAcknowledge.Value);
            else if (status.AnnouncedLevel.HasValue) symbol = GetLevelAnnouncementSymbol(status, levelAcknowledgement);
            Announcement.SetSymbol(symbol);
            Announcement.DelayType = modeAcknowledgement && status.ModeToAcknowledge == Mode.SR;
            Announcement.SetAcknowledgeable(modeAcknowledgement || levelAcknowledgement);
        }
        void UpdateTrackConditions(IList<int> conditions)
        {
            // A symbol shall not change its position while it is being displayed
            for (int i = 0; i < 3; i++)
            {
                if (ShownTrackConditions[i] != 0 && !conditions.Contains(ShownTrackConditions[i])) ShownTrackConditions[i] = 0;
            }
            foreach (var condition in conditions)
            {
                if (ShownTrackConditions.Contains(condition)) continue;
                int position = Array.IndexOf(ShownTrackConditions, 0);
                if (position < 0) break;
                ShownTrackConditions[position] = condition;
            }
            for (int i = 0; i < 3; i++)
            {
                int condition = ShownTrackConditions[i];
                string symbol = condition == 100 ? "LX_01.bmp" : $"TC_{condition:00}.bmp";
                TrackConditions[i].SetSymbol(condition != 0 && DMI.TextureExists(symbol) ? symbol : null);
            }
        }
        static string GetModeSymbol(Mode mode)
        {
            switch (mode)
            {
                case Mode.SH: return "MO_01.bmp";
                case Mode.TR: return "MO_04.bmp";
                case Mode.PT: return "MO_06.bmp";
                case Mode.OS: return "MO_07.bmp";
                case Mode.SR: return "MO_09.bmp";
                case Mode.FS: return "MO_11.bmp";
                case Mode.NL: return "MO_12.bmp";
                case Mode.SB: return "MO_13.bmp";
                case Mode.RV: return "MO_14.bmp";
                case Mode.UN: return "MO_16.bmp";
                case Mode.SF: return "MO_18.bmp";
                case Mode.SN: return "MO_19.bmp";
                case Mode.LS: return "MO_21.bmp";
                default: return null;
            }
        }
        static string GetModeAcknowledgementSymbol(Mode mode)
        {
            switch (mode)
            {
                case Mode.SH: return "MO_02.bmp";
                case Mode.TR: return "MO_05.bmp";
                case Mode.OS: return "MO_08.bmp";
                case Mode.SR: return "MO_10.bmp";
                case Mode.RV: return "MO_15.bmp";
                case Mode.UN: return "MO_17.bmp";
                case Mode.SN: return "MO_20.bmp";
                case Mode.LS: return "MO_22.bmp";
                default: return null;
            }
        }
        static int GetLevelNumber(Level level)
        {
            switch (level)
            {
                case Level.N0: return 1;
                case Level.NTC: return 2;
                case Level.N1: return 3;
                case Level.N2: return 4;
                default: return 5;
            }
        }
        string GetLevelSymbol(ETCSStatus status)
        {
            if (!status.LevelShown) return null;
            string name = $"LE_{GetLevelNumber(status.CurrentLevel):00}";
            return AddNationalSystem(name, status.CurrentLevel, status.CurrentNTC);
        }
        string GetLevelAnnouncementSymbol(ETCSStatus status, bool acknowledgement)
        {
            var level = status.AnnouncedLevel.Value;
            string name = $"LE_{4 + 2 * GetLevelNumber(level) + (acknowledgement ? 1 : 0):00}";
            return AddNationalSystem(name, level, status.AnnouncedNTC);
        }
        /// <summary>
        /// Some National Systems have their own symbol for level NTC
        /// </summary>
        string AddNationalSystem(string name, Level level, int ntc)
        {
            if (level == Level.NTC)
            {
                string national = $"{name}_{ntc}.bmp";
                if (DMI.TextureExists(national)) return national;
            }
            return name + ".bmp";
        }
    }

    /// <summary>
    /// Area G13, local time
    /// </summary>
    public class LocalTimeArea : DMIArea
    {
        const float FontHeight = 10;
        WindowTextFont Font;
        TextPrimitive Text;
        string CurrentText = "";
        public LocalTimeArea(DriverMachineInterface dmi) : base(dmi, 63, dmi.IsSoftLayout ? 30 : 50)
        {
            Layer = -1;
            ScaleChanged();
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            var seconds = (int)DMI.CurrentTime;
            var text = $"{seconds / 3600 % 24:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
            if (text == CurrentText) return;
            CurrentText = text;
            SetText();
        }
        void SetText()
        {
            Text = CreateCenteredText(CurrentText, Width / 2f, Height / 2f, ColorGrey, Font);
        }
        public override void ScaleChanged()
        {
            Font = GetFont(FontHeight);
            SetText();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            DrawText(spriteBatch, drawPosition, Text);
        }
    }

    /// <summary>
    /// Area G12, geographical position
    /// </summary>
    public class GeographicalPositionArea : SymbolArea
    {
        const float FontHeightKilometres = 12;
        const float FontHeightMetres = 10;
        WindowTextFont FontKilometres;
        WindowTextFont FontMetres;
        TextPrimitive Kilometres;
        TextPrimitive Metres;
        bool PositionShown = true;
        int? CurrentPosition;
        public GeographicalPositionArea(DriverMachineInterface dmi) : base(Viewer.Catalog.GetString("Geographical position"), 120, dmi.IsSoftLayout ? 30 : 50, dmi)
        {
            PressedAction = () => PositionShown = !PositionShown;
            SetFont();
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            Enabled = status.GeographicalPositionM >= 0;
            SetSymbol(Enabled && !PositionShown && !DMI.IsSoftLayout ? "DR_03.bmp" : null);
            int? position = Enabled && PositionShown ? (int?)status.GeographicalPositionM.Value : null;
            BackgroundColor = position.HasValue ? ColorGrey : Color.Transparent;
            if (position == CurrentPosition) return;
            CurrentPosition = position;
            SetText();
        }
        void SetText()
        {
            if (!CurrentPosition.HasValue)
            {
                Kilometres = Metres = null;
                return;
            }
            string km = (CurrentPosition.Value / 1000).ToString();
            string m = (CurrentPosition.Value % 1000).ToString("000");
            float space = 4;
            float widthKm = FontKilometres.MeasureString(km) / Scale;
            float widthM = FontMetres.MeasureString(m) / Scale;
            float left = (Width - widthKm - space - widthM) / 2;
            Kilometres = CreateRightAlignedText(km, left + widthKm, Height / 2f, Color.Black, FontKilometres);
            Metres = CreateRightAlignedText(m, left + widthKm + space + widthM, Height / 2f, Color.Black, FontMetres);
        }
        void SetFont()
        {
            FontKilometres = GetFont(FontHeightKilometres);
            FontMetres = GetFont(FontHeightMetres);
            SetText();
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetFont();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            DrawText(spriteBatch, drawPosition, Kilometres);
            DrawText(spriteBatch, drawPosition, Metres);
        }
    }

    /// <summary>
    /// Area G. Areas G1 to G10 are used by automatic train operation, which is not implemented, so they are not shown.
    /// </summary>
    public class MonitoringInformation
    {
        public readonly GeographicalPositionArea GeographicalPosition;
        public MonitoringInformation(DriverMachineInterface dmi, DMIWindow window, Point position)
        {
            window.AddToLayout(new SymbolArea(63, dmi.IsSoftLayout ? 30 : 50, dmi), new Point(position.X, position.Y + 100)); // G11
            window.AddToLayout(GeographicalPosition = new GeographicalPositionArea(dmi), new Point(position.X + 63, position.Y + 100)); // G12
            window.AddToLayout(new LocalTimeArea(dmi), new Point(position.X + 63 + 120, position.Y + 100)); // G13
        }
        public void Update(ETCSStatus status) { }
    }

    /// <summary>
    /// Cab control shown inside the display, e.g. the state of the doors or the pantographs
    /// </summary>
    public class CabIconArea : DMIArea
    {
        readonly CabViewDiscreteRenderer Icon;
        Texture2D Texture;
        public CabIconArea(CabViewDiscreteRenderer icon, int width, int height, DriverMachineInterface dmi) : base(dmi, width, height)
        {
            Icon = icon;
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            Texture = Icon.GetETCSIcon();
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            var texture = Texture;
            if (texture == null) return;
            float scale = Math.Min(Width * Scale / texture.Width, Height * Scale / texture.Height);
            var position = new Vector2(drawPosition.X + (Width * Scale - texture.Width * scale) / 2, drawPosition.Y + (Height * Scale - texture.Height * scale) / 2);
            spriteBatch.Draw(texture, position, null, Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    /// <summary>
    /// Question box shown in the planning area to ask the driver if the track ahead is free
    /// </summary>
    public class TrackAheadFreeArea
    {
        class AnswerButton : DMIButton
        {
            const float FontHeight = 12;
            TextPrimitive Text;
            public AnswerButton(DriverMachineInterface dmi) : base(Viewer.Catalog.GetString("Track ahead free"), true, null, 82, 50, dmi)
            {
                BackgroundColor = ColorMediumGrey;
                ScaleChanged();
            }
            public override void ScaleChanged()
            {
                Text = CreateCenteredText(Viewer.Catalog.GetString("Yes"), Width / 2f, Height / 2f, Color.Black, GetFont(FontHeight));
            }
            public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
            {
                base.Draw(spriteBatch, drawPosition);
                DrawFieldBorder(spriteBatch, drawPosition);
                DrawText(spriteBatch, drawPosition, Text);
            }
        }
        readonly SymbolArea Question;
        readonly AnswerButton Answer;
        public TrackAheadFreeArea(DriverMachineInterface dmi, DMIWindow window, Point position)
        {
            Question = new SymbolArea(162, 50, dmi, 0) { BackgroundColor = ColorDarkGrey, FieldBorder = true };
            Question.SetSymbol("DR_02.bmp");
            Answer = new AnswerButton(dmi);
            Answer.PressedAction = () => dmi.SendDriverAction(new DMIDriverAction(DMIDriverActionType.TrackAheadFree));
            window.AddToLayout(Question, position);
            window.AddToLayout(Answer, new Point(position.X + 162, position.Y));
        }
        public void Update(ETCSStatus status)
        {
            Question.Visible = Answer.Visible = Answer.Enabled = status.TrackAheadFreeRequested;
        }
    }
}
