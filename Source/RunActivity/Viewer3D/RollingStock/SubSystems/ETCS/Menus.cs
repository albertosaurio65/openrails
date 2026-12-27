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
using ORTS.Scripting.Api.ETCS;
using System;
using System.Collections.Generic;
using System.Linq;
using static Orts.Viewer3D.RollingStock.Subsystems.ETCS.DriverMachineInterface;

namespace Orts.Viewer3D.RollingStock.SubSystems.ETCS
{
    /// <summary>
    /// Buttons to open the sub-level windows, in area F
    /// </summary>
    public class MenuBar
    {
        public readonly IList<DMIButton> Buttons = new List<DMIButton>();
        public MenuBar(DriverMachineInterface dmi)
        {
            AddButton(dmi, "main", Viewer.Catalog.GetString("Main"), Viewer.Catalog.GetString("Main"));
            AddButton(dmi, "override", Viewer.Catalog.GetString("Over-\nride"), Viewer.Catalog.GetString("Override"));
            AddButton(dmi, "data_view", Viewer.Catalog.GetString("Data\nview"), Viewer.Catalog.GetString("Data view"));
            AddButton(dmi, "spec", Viewer.Catalog.GetString("Spec"), Viewer.Catalog.GetString("Special"));
            Buttons.Add(new DMIIconButton("SE_04.bmp", "SE_04.bmp", Viewer.Catalog.GetString("Settings"), true, () => Navigate(dmi, "settings"), ButtonWidth(dmi), 50, dmi));
        }
        void AddButton(DriverMachineInterface dmi, string name, string caption, string displayName)
        {
            Buttons.Add(new DMITextButton(caption, displayName, true, () => Navigate(dmi, name), ButtonWidth(dmi), 50, dmi));
        }
        static int ButtonWidth(DriverMachineInterface dmi) => dmi.IsSoftLayout ? DMISoftKeys.FWidth : 60;
        static void Navigate(DriverMachineInterface dmi, string name)
        {
            dmi.SendDriverAction(new DMIDriverAction(DMIDriverActionType.Navigation) { Name = name });
        }
        public void Update(ETCSStatus status)
        {
            foreach (var button in Buttons)
            {
                button.Visible = status.NavigationButtonsShown;
                button.Enabled = status.NavigationButtonsShown && status.ActiveSubwindow == null;
            }
        }
    }

    public class MenuWindow : DMISubwindow
    {
        // Rows below the seventh one are used by the close button
        const int MaxButtons = 14;
        Texture2D HourGlassTexture;
        readonly DMIMenuWindowDefinition Definition;
        readonly List<(DMIButton Button, DMIButtonDefinition Definition)> Buttons = new List<(DMIButton, DMIButtonDefinition)>();
        readonly List<(DMIArea Area, int Page)> PagedAreas = new List<(DMIArea, int)>();
        int KeyPage;
        public MenuWindow(DMIMenuWindowDefinition definition, DriverMachineInterface dmi) : base(definition.WindowTitle, false, dmi)
        {
            Definition = definition;
            HourGlassTexture = DMI.LoadTexture("ST_05.bmp");
            if (IsSoftLayout) AddSoftKeys();
            for (int i = 0; !IsSoftLayout && i < definition.Buttons.Count && i < MaxButtons; i++)
            {
                var button = CreateButton(definition.Buttons[i], 153, dmi);
                if (button == null) continue;
                Buttons.Add((button, definition.Buttons[i]));
                AddToLayout(button, new Point(i % 2 * 153, 50 + 50 * (i / 2)));
            }
            Visible = true;
        }
        /// <summary>
        /// Buttons are identified by a number, and their descriptions are shown in a list
        /// </summary>
        void AddSoftKeys()
        {
            int count = Definition.Buttons.Count;
            int keysPerPage = count > 10 ? 9 : 10;
            for (int i = 0; i < count; i++)
            {
                var definition = Definition.Buttons[i];
                if (definition == null) continue;
                int key = i % keysPerPage + 1;
                var button = new DMITextButton(key.ToString(), definition.ConfirmerCaption, true, () => DMI.SendButtonPressed(definition), DMISoftKeys.FWidth, DMISoftKeys.FHeight, DMI, 16);
                button.Enabled = definition.Enabled;
                button.DelayType = definition.DelayType;
                var label = new DMIKeyLabel(key.ToString(), (definition as DMITextButtonDefinition)?.Label ?? definition.ConfirmerCaption, button, DMI);
                Buttons.Add((button, definition));
                AddToLayout(button, DMISoftKeys.F(key));
                AddToLayout(label, new Point(InputAreaX, 100 + DMIKeyLabel.RowHeight * (key - 1)));
                PagedAreas.Add((button, i / keysPerPage));
                PagedAreas.Add((label, i / keysPerPage));
            }
            if (count > 10)
            {
                int pages = (count - 1) / keysPerPage + 1;
                var more = new DMIIconButton("NA_23.bmp", "NA_23.bmp", Viewer.Catalog.GetString("More"), true, () => SetKeyPage((KeyPage + 1) % pages), DMISoftKeys.FWidth, DMISoftKeys.FHeight, DMI);
                more.Enabled = true;
                AddToLayout(more, DMISoftKeys.F(10));
            }
            AddToLayout(new DMIAcknowledgeKey(DMI), DMISoftKeys.H(7));
            SetKeyPage(0);
        }
        void SetKeyPage(int page)
        {
            KeyPage = page;
            foreach (var item in PagedAreas) item.Area.Visible = item.Page == page;
        }
        /// <summary>
        /// Create a button that informs the TCS when it is pressed
        /// </summary>
        public static DMIButton CreateButton(DMIButtonDefinition definition, int width, DriverMachineInterface dmi, int height = 50, int fontHeight = 12)
        {
            DMIButton button;
            if (definition is DMITextButtonDefinition text)
                button = new DMITextButton(text.Label, definition.ConfirmerCaption, true, () => dmi.SendButtonPressed(definition), width, height, dmi, fontHeight);
            else if (definition is DMIIconButtonDefinition icon)
                button = new DMIIconButton(icon.EnabledIconName, icon.DisabledIconName, definition.ConfirmerCaption, true, () => dmi.SendButtonPressed(definition), width, height, dmi);
            else
                return null;
            button.Enabled = definition.Enabled;
            button.DelayType = definition.DelayType;
            return button;
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            CloseButton.Enabled = Definition.CloseEnabled;
            foreach (var (button, definition) in Buttons)
            {
                button.Enabled = definition.Enabled;
            }
            base.PrepareFrame(status);
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            HourGlassTexture = DMI.LoadTexture("ST_05.bmp");
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            if (Visible && Definition.HourGlass)
            {
                // The hourglass moves from left to right along the title
                float x = InputAreaX + 42 + DMI.CurrentTime * 26 % (IsSoftLayout ? 204 : 244);
                DrawSymbol(spriteBatch, HourGlassTexture, drawPosition, x, 2);
            }
        }
    }

    /// <summary>
    /// List of texts and their values, with several pages if necessary
    /// </summary>
    public class DataViewWindow : DMISubwindow
    {
        const int RowsPerPage = 14;
        const int RowHeight = 24;
        const int FontHeight = 12;
        readonly int LabelRight;
        readonly int ValueLeft;
        readonly int ValueRight;
        readonly DMIDataViewDefinition Definition;
        readonly List<(string Label, string Value)> Rows = new List<(string, string)>();
        readonly DMIButton NextButton;
        readonly DMIButton PrevButton;
        List<TextPrimitive> RowTexts = new List<TextPrimitive>();
        int Page;
        int NumPages => Math.Max((Rows.Count - 1) / RowsPerPage + 1, 1);
        public DataViewWindow(DMIDataViewDefinition definition, DriverMachineInterface dmi) : base(definition.WindowTitle, false, dmi)
        {
            Definition = definition;
            LabelRight = InputAreaX + (IsSoftLayout ? 157 : 185);
            ValueLeft = LabelRight + 10;
            ValueRight = InputAreaX + (IsSoftLayout ? 266 : 306);
            var font = GetFont(FontHeight);
            foreach (var entry in definition.Values)
            {
                // Long numbers are divided in groups of 8 characters
                var label = entry.Key ?? "";
                var value = entry.Value ?? "";
                bool divide = value.Length > 8 && value.All(char.IsDigit);
                var labelLines = GetLines(label, LabelRight - InputAreaX - 5, font);
                var valueLines = new List<string>();
                for (int i = 0; divide && i < value.Length; i += 8)
                {
                    valueLines.Add(value.Substring(i, Math.Min(8, value.Length - i)));
                }
                if (!divide) valueLines = GetLines(value, ValueRight - ValueLeft, font);
                for (int i = 0; i < Math.Max(labelLines.Count, valueLines.Count); i++)
                {
                    Rows.Add((i < labelLines.Count ? labelLines[i] : "", i < valueLines.Count ? valueLines[i] : ""));
                }
            }
            PrevButton = new DMIIconButton("NA_18.bmp", "NA_19.bmp", Viewer.Catalog.GetString("Previous"), true, () => SetPage(Page - 1), NavigationButtonWidth, NavigationButtonHeight, dmi);
            NextButton = new DMIIconButton("NA_17.bmp", "NA_18.2.bmp", Viewer.Catalog.GetString("Next"), true, () => SetPage(Page + 1), NavigationButtonWidth, NavigationButtonHeight, dmi);
            if (NumPages > 1)
            {
                AddToLayout(PrevButton, IsSoftLayout ? DMISoftKeys.H(3) : new Point(82, 400));
                AddToLayout(NextButton, IsSoftLayout ? DMISoftKeys.H(4) : new Point(164, 400));
            }
            SetPage(0);
            Visible = true;
        }
        void SetPage(int page)
        {
            Page = Math.Min(Math.Max(page, 0), NumPages - 1);
            PrevButton.Enabled = Page > 0;
            NextButton.Enabled = Page < NumPages - 1;
            if (IsSoftLayout)
            {
                // The same key is used to close the window and to return to the previous page
                CloseButton.Visible = !PrevButton.Enabled;
                PrevButton.Visible = PrevButton.Enabled;
                NextButton.Visible = NextButton.Enabled;
            }
            SetTitle(NumPages > 1 ? $"{Definition.WindowTitle} ({Page + 1}/{NumPages})" : Definition.WindowTitle);
            SetRows();
        }
        void SetRows()
        {
            var font = GetFont(FontHeight);
            var texts = new List<TextPrimitive>();
            for (int i = 0; i < RowsPerPage && Page * RowsPerPage + i < Rows.Count; i++)
            {
                var (label, value) = Rows[Page * RowsPerPage + i];
                float y = 50 + RowHeight * i + RowHeight / 2f;
                if (label != "") texts.Add(CreateRightAlignedText(label, LabelRight, y, ColorGrey, font));
                if (value != "") texts.Add(new TextPrimitive(new Point(ValueLeft, (int)Math.Round(y - font.Height / Scale / 2)), ColorGrey, value, font));
            }
            RowTexts = texts;
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetRows();
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            CloseButton.Enabled = Definition.CloseEnabled;
            base.PrepareFrame(status);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            if (!Visible) return;
            foreach (var text in RowTexts) DrawText(spriteBatch, drawPosition, text);
        }
    }

    /// <summary>
    /// Window to confirm the data introduced before. Yes is selected by default.
    /// </summary>
    public class DataValidationWindow : DMISubwindow
    {
        const int FontHeight = 12;
        readonly DMIDataValidationDefinition Definition;
        readonly DataEntryField.FieldDataArea Field;
        bool Accepted = true;
        List<TextPrimitive> EchoTexts = new List<TextPrimitive>();
        public DataValidationWindow(DMIDataValidationDefinition definition, DriverMachineInterface dmi) : base(definition.WindowTitle, true, dmi)
        {
            Definition = definition;
            Field = new DataEntryField.FieldDataArea(Viewer.Catalog.GetString("Accept"), false, dmi) { BackgroundColor = ColorMediumGrey, ShowButtonBorder = false };
            Field.PressedAction = Send;
            AddToLayout(Field, new Point(InputAreaX, 0));
            AddKey(Viewer.Catalog.GetString("No"), false, IsSoftLayout ? DMISoftKeys.F(7) : new Point(InputAreaX, 300));
            AddKey(Viewer.Catalog.GetString("Yes"), true, IsSoftLayout ? DMISoftKeys.F(8) : new Point(InputAreaX + 102, 300));
            if (IsSoftLayout)
                AddToLayout(new DMISoftKey(Field, "NA_20.bmp", "NA_20.bmp", DMISoftKeys.HWidth, DMISoftKeys.H7Height, dmi), DMISoftKeys.H(7));
            SetValue(true);
            SetEchoTexts();
            Visible = true;
        }
        void AddKey(string caption, bool value, Point position)
        {
            AddToLayout(new DMITextButton(caption, caption, false, () => SetValue(value), IsSoftLayout ? DMISoftKeys.FWidth : 102, 50, DMI) { Enabled = true }, position);
        }
        void SetValue(bool accepted)
        {
            Accepted = accepted;
            Field.SetText(accepted ? Viewer.Catalog.GetString("Yes") : Viewer.Catalog.GetString("No"), Color.Black);
        }
        void Send()
        {
            var values = new Dictionary<string, string>();
            foreach (var entry in Definition.Values) values[entry.Key] = entry.Value;
            DMI.SendDriverAction(new DMIDriverAction(DMIDriverActionType.DataEntryComplete) { WindowTitle = Definition.WindowTitle, Values = values, Validated = Accepted });
        }
        public override List<DMIEchoText> GetEchoTexts()
        {
            return Definition.Values.Select(entry => new DMIEchoText(entry.Key, entry.Value, Color.White)).ToList();
        }
        void SetEchoTexts()
        {
            var font = GetFont(FontHeight);
            var texts = new List<TextPrimitive>();
            // In split screens, texts are located between the field and the keyboard
            int y = IsSplit ? 60 : 100;
            int center = IsSplit ? 190 : 204;
            foreach (var entry in Definition.Values)
            {
                string label = GetSingleLine(entry.Key);
                float width = font.MeasureString(label) / Scale;
                texts.Add(new TextPrimitive(new Point((int)(center - 5 - width), y), Color.White, label, font));
                texts.Add(new TextPrimitive(new Point(center + 5, y), Color.White, entry.Value, font));
                y += 2 * FontHeight;
            }
            EchoTexts = texts;
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            SetEchoTexts();
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            CloseButton.Enabled = Definition.CloseEnabled;
            base.PrepareFrame(status);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            if (!Visible || UsesLeftDisplay) return;
            foreach (var text in EchoTexts) DrawText(spriteBatch, drawPosition, text);
        }
    }
}
