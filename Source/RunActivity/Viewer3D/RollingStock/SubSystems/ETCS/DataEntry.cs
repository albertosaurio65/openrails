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
using Orts.Viewer3D.RollingStock.Subsystems.ETCS;
using static Orts.Viewer3D.RollingStock.Subsystems.ETCS.DriverMachineInterface;
using ORTS.Scripting.Api.ETCS;
using System;
using System.Collections.Generic;
using System.Linq;
using Orts.Viewer3D.Popups;

namespace Orts.Viewer3D.RollingStock.SubSystems.ETCS
{
    public class Keyboard
    {
        public readonly IList<DMIButton> Keys = new List<DMIButton>();
        /// <summary>
        /// If the DMI has physical keys, descriptions of the keys and separate key to delete
        /// </summary>
        public readonly IList<DMIKeyLabel> KeyLabels = new List<DMIKeyLabel>();
        public DMIButton DeleteKey { get; private set; }
        public readonly DMIButton MoreKey;
        public int CurrentKeyPage { get; private set; }
        public readonly int MaxKeys;
        protected readonly int KeyWidth;
        // If there are too many keys, the last one is used to change the page
        public int KeysPerPage => Keys.Count > MaxKeys ? MaxKeys - 1 : MaxKeys;
        public Keyboard(DataEntryField field)
        {
            MaxKeys = field.DMI.IsSoftLayout ? 10 : 12;
            KeyWidth = GetKeyWidth(field.DMI);
            MoreKey = new DMIIconButton("NA_23.bmp", "NA_23.bmp", Viewer.Catalog.GetString("More"), false, () =>
            {
                CurrentKeyPage++;
                if (CurrentKeyPage * KeysPerPage >= Keys.Count) CurrentKeyPage = 0;
                field.DataEntryWindow.PrepareLayout();
            }, KeyWidth, 50, field.DMI);
            MoreKey.Enabled = true;
        }
        public static int GetKeyWidth(DriverMachineInterface dmi) => dmi.IsSoftLayout ? DMISoftKeys.FWidth : 102;
        protected void AddDeleteKey(DataEntryField field)
        {
            bool soft = field.DMI.IsSoftLayout;
            var key = new DMIIconButton("NA_21.bmp", "NA_21.bmp", Viewer.Catalog.GetString("Delete"), false, () => field.HandleKeyPress("DEL"), soft ? DMISoftKeys.HWidth : KeyWidth, soft ? DMISoftKeys.HHeight : 50, field.DMI);
            key.Enabled = true;
            if (soft) DeleteKey = key;
            else Keys.Add(key);
        }
    }
    public class AlphanumericKeyboard : Keyboard
    {
        public class AlphanumericButton : DMIButton
        {
            string Number;
            string Letters;
            TextPrimitive NumberText;
            TextPrimitive LettersText;
            readonly int FontHeightNumber = 16;
            readonly int FontHeightLetters = 10;
            public AlphanumericButton(string num, string letters, DataEntryField field) : base(num + " "+ letters, false, () => field.HandleKeyPress(num+ letters), GetKeyWidth(field.DMI), 50, field.DMI, true)
            {
                Number = num+" ";
                Letters = letters;
                SetText();
            }
            public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
            {
                base.Draw(spriteBatch, drawPosition);
                {
                    int x = drawPosition.X + (int)Math.Round(NumberText.Position.X * Scale);
                    int y = drawPosition.Y + (int)Math.Round(NumberText.Position.Y * Scale);
                    NumberText.Draw(spriteBatch, new Point(x, y));
                }
                {
                    int x = drawPosition.X + (int)Math.Round(LettersText.Position.X * Scale);
                    int y = drawPosition.Y + (int)Math.Round(LettersText.Position.Y * Scale);
                    LettersText.Draw(spriteBatch, new Point(x, y));
                }
            }
            public override void ScaleChanged()
            {
                base.ScaleChanged();
                SetText();
            }
            void SetText()
            {
                var f1 = GetFont(FontHeightNumber);
                var f2 = GetFont(FontHeightLetters);
                var size1 = (int)(f1.MeasureString(Number) / Scale);
                var size2 = (int)(f2.MeasureString(Letters) / Scale);
                NumberText = new TextPrimitive(new Point((Width - size1 - size2) / 2, (Height - FontHeightNumber) / 2), ColorGrey, Number, f1);
                LettersText = new TextPrimitive(new Point((Width - size1 - size2) / 2 + size1, (Height + FontHeightNumber) / 2 - FontHeightLetters), ColorGrey, Letters, f2);
            }
        }
        public AlphanumericKeyboard(DataEntryField field) : base(field)
        {
            Keys.Add(new DMITextButton("1", "1", false, () => field.HandleKeyPress("1"), KeyWidth, 50, field.DMI, 16));
            Keys.Add(new AlphanumericButton("2", "abc", field));
            Keys.Add(new AlphanumericButton("3", "def", field));
            Keys.Add(new AlphanumericButton("4", "ghi", field));
            Keys.Add(new AlphanumericButton("5", "jkl", field));
            Keys.Add(new AlphanumericButton("6", "mno", field));
            Keys.Add(new AlphanumericButton("7", "pqrs", field));
            Keys.Add(new AlphanumericButton("8", "tuv", field));
            Keys.Add(new AlphanumericButton("9", "wxyz", field));
            AddDeleteKey(field);
            Keys.Add(new DMITextButton("0", "0", false, () => field.HandleKeyPress("0"), KeyWidth, 50, field.DMI, 16));
            foreach (var key in Keys)
            {
                key.Enabled = true;
            }
            if (field.DMI.IsSoftLayout) return;
            var dotkey = new DMITextButton(".", ".", false, () => field.HandleKeyPress("."), 102, 50, field.DMI);
            Keys.Add(dotkey);
        }
    }
    public class NumericKeyboard : Keyboard
    {
        public NumericKeyboard(DataEntryField field, bool enhanced = false) : base(field)
        {
            foreach (int i in Enumerable.Range(1, 10 - 1))
            {
                string digitname = i.ToString();
                // There is no key for the decimal point below the screen
                if (i == 1 && enhanced && field.DMI.IsSoftLayout) Keys.Add(new AlphanumericKeyboard.AlphanumericButton("1", ".", field));
                else Keys.Add(new DMITextButton(digitname, digitname, false, () => field.HandleKeyPress(digitname), KeyWidth, 50, field.DMI, 16));
            }
            AddDeleteKey(field);
            Keys.Add(new DMITextButton("0", "0", false, () => field.HandleKeyPress("0"), KeyWidth, 50, field.DMI, 16));
            foreach (var key in Keys)
            {
                key.Enabled = true;
            }
            if (field.DMI.IsSoftLayout) return;
            var dotkey = new DMITextButton(".", ".", false, () => field.HandleKeyPress("."), 102, 50, field.DMI, 16);
            dotkey.Enabled = enhanced;
            Keys.Add(dotkey);
        }
    }
    public class DedicateKeyboard : Keyboard
    {
        public DedicateKeyboard(List<string> keyLabels, DataEntryField field) : base(field)
        {
            int i = 0;
            foreach (string label in keyLabels)
            {
                if (label == null)
                {
                    Keys.Add(null);
                    KeyLabels.Add(null);
                    i++;
                    continue;
                }
                bool soft = field.DMI.IsSoftLayout;
                string number = ((keyLabels.Count > MaxKeys ? i % (MaxKeys - 1) : i) + 1).ToString();
                DMIButton but = new DMITextButton(soft ? number : label, label, false, () => field.HandleKeyPress(label), KeyWidth, 50, field.DMI, soft ? 16 : 12);
                but.Enabled = true;
                Keys.Add(but);
                if (soft) KeyLabels.Add(new DMIKeyLabel(number, label, but, field.DMI));
                i++;
            }
        }
    }
    public class DataEntryField
    {
        public readonly DriverMachineInterface DMI;
        public readonly DataEntryWindow DataEntryWindow;
        public Keyboard Keyboard;
        public string AcceptedValue { get; private set; }
        string KeyboardValue;
        string CurrentValue;
        string PreviousValue;
        public bool HideEcho => Field.HideEcho;
        public bool Selected { get; private set; }
        public bool Accepted { get; private set; }
        public bool TechnicalRangeInvalid;
        public bool TechnicalResolutionInvalid;
        public bool OperationalRangeInvalid;
        public bool TechnicalCrossCheckInvalid;
        public bool OperationalCrossCheckInvalid;

        public readonly FieldLabelArea LabelArea;
        public readonly FieldDataArea DataArea;
        public DMIArea.TextPrimitive LabelEchoText;
        public DMIArea.TextPrimitive DataEchoText;
        int Index;
        public readonly string Name;
        DMIDataEntryValue Field;
        int CursorIndex;
        float LastKeypress;
        const int MaxLength = 16;
        public class FieldLabelArea : DMIArea
        {
            List<TextPrimitive> Label = new List<TextPrimitive>();
            readonly int FontHeightDataField = 12;
            string Name;
            public FieldLabelArea(string name, DriverMachineInterface dmi) : base(dmi, dmi.IsSoftLayout ? 164 : 204, 50)
            {
                Name = name;
                BackgroundColor = ColorDarkGrey;
                SetText();
            }
            public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
            {
                base.Draw(spriteBatch, drawPosition);

                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorMediumGrey);

                foreach (var text in Label) DrawText(spriteBatch, drawPosition, text);
            }
            public override void ScaleChanged()
            {
                base.ScaleChanged();
                SetText();
            }
            void SetText()
            {
                var font = GetFont(FontHeightDataField);
                var lines = GetLines(Name, Width - 20, font);
                var texts = new List<TextPrimitive>();
                for (int i = 0; i < lines.Count; i++)
                {
                    var size = (int)(font.MeasureString(lines[i]) / Scale);
                    texts.Add(new TextPrimitive(new Point(Width-10-size, (Height-FontHeightDataField)/2 + FontHeightDataField*(2*i - lines.Count + 1)), ColorGrey, lines[i], font));
                }
                Label = texts;
            }
        }
        public class FieldDataArea : DMIButton
        {
            const int DigitsPerLine = 8;
            string DataText = "";
            Color DataColor = Color.Transparent;
            List<TextPrimitive> Data = new List<TextPrimitive>();
            readonly int FontHeightDataField = 12;
            readonly bool HasLabel;
            public bool CursorVisible;
            Rectangle Cursor;
            int CursorIndex;
            public FieldDataArea(string name, bool hasLabel, DriverMachineInterface dmi) : base(name, true, null, hasLabel ? 102 : (dmi.IsSoftLayout ? 266 : 306), 50, dmi)
            {
                HasLabel = hasLabel;
                Enabled = true;
                SetLines();
            }
            public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
            {
                base.Draw(spriteBatch, drawPosition);

                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorMediumGrey);

                if (CursorVisible && DMI.Blinker2Hz)
                {
                    DrawIntRectangle(spriteBatch, drawPosition, Cursor.X, Cursor.Y, Cursor.Width, Cursor.Height, Color.Black);
                }

                foreach (var text in Data) DrawText(spriteBatch, drawPosition, text);
            }
            public override void ScaleChanged()
            {
                base.ScaleChanged();
                SetLines();
                UpdateCursor(CursorIndex);
            }
            public void SetText(string text, Color color)
            {
                DataText = text ?? "";
                DataColor = color;
                SetLines();
            }
            // Long numbers (e.g. RBC phone number) are divided in two lines, with groups of 4 digits
            bool Divided => HasLabel && DataText.Length > DigitsPerLine && DataText.All(char.IsDigit);
            static string GroupDigits(string line) => line.Length > 4 ? line.Insert(4, " ") : line;
            void SetLines()
            {
                var font = GetFont(FontHeightDataField);
                var lines = new List<string>();
                for (int i = 0; Divided && i < DataText.Length; i += DigitsPerLine)
                {
                    lines.Add(GroupDigits(DataText.Substring(i, Math.Min(DigitsPerLine, DataText.Length - i))));
                }
                if (lines.Count == 0) lines.Add(DataText);
                Data = lines.Select((line, i) => new TextPrimitive(new Point(10, GetLineY(i, lines.Count)), DataColor, line, font)).ToList();
            }
            int GetLineY(int line, int count) => (Height - FontHeightDataField) / 2 + FontHeightDataField * (2 * line - count + 1);
            public void UpdateCursor(int cursorIndex)
            {
                CursorIndex = cursorIndex;
                int line = 0;
                string previous = DataText.Substring(0, Math.Min(cursorIndex, DataText.Length));
                if (Divided)
                {
                    line = Math.Min(previous.Length / DigitsPerLine, Data.Count - 1);
                    previous = previous.Substring(line * DigitsPerLine);
                    previous = previous.Length == 4 ? previous + " " : GroupDigits(previous);
                }
                var font = Data[line].Font;
                float length = font.MeasureString(previous) / Scale;
                float charlength = font.MeasureString(cursorIndex < DataText.Length ? DataText[cursorIndex].ToString() : "8") / Scale;
                Cursor = new Rectangle(10 + (int)length, GetLineY(line, Data.Count) + FontHeightDataField + 3, (int)charlength, 1);
            }
        }
        public DataEntryField(DMIDataEntryValue field, int index, DataEntryWindow window, bool singleField)
        {
            Name = field.Name ?? "";
            Field = field;
            AcceptedValue = PreviousValue = CurrentValue = field.Value ?? "";
            KeyboardValue = "";
            Index = index;
            DataEntryWindow = window;
            DMI = DataEntryWindow.DMI;

            DataArea = new FieldDataArea(Name, !singleField, DMI);
            if (!singleField)
            {
                LabelArea = new FieldLabelArea(Name, DMI);
                // The label is also sensitive
                DataArea.ExtendedSensitiveArea = new Rectangle(LabelArea.Width, 0, 0, 0);
                SetLabelEchoText();
            }

            if (field.Keyboard.Type == DMIKeyboard.KeyboardType.Dedicate) Keyboard = new DedicateKeyboard(field.Keyboard.KeyLabels, this);
            else if (field.Keyboard.Type == DMIKeyboard.KeyboardType.Numeric) Keyboard = new NumericKeyboard(this);
            else if (field.Keyboard.Type == DMIKeyboard.KeyboardType.EnhancedNumeric) Keyboard = new NumericKeyboard(this, true);
            else if (field.Keyboard.Type == DMIKeyboard.KeyboardType.Alphanumeric) Keyboard = new AlphanumericKeyboard(this);

            DataArea.PressedAction = () => DataEntryWindow.FieldSelected(Index);
            DataArea.ShowButtonBorder = false;

            UpdateText();
        }
        public void SetSelected(bool val)
        {
            DataArea.CursorVisible = val;
            if (Selected != val)
            {
                Selected = val;
                CurrentValue = PreviousValue;
                if (Selected) KeyboardValue = "";
            }
            UpdateText();
        }
        public void SetAccepted(bool val)
        {
            if (Accepted != val)
            {
                Accepted = val;
                if (Accepted) AcceptedValue = CurrentValue;
                else AcceptedValue = "";
                PreviousValue = AcceptedValue;
                if (!Selected) CurrentValue = PreviousValue;
            }
            UpdateText();
        }
        public bool HasValue => !string.IsNullOrEmpty(CurrentValue);
        public string EnteredValue => CurrentValue;
        /// <summary>
        /// Show the result of the checks performed by the TCS
        /// </summary>
        public void SetCheckResult(bool technicalRangeValid, bool technicalResolutionValid, bool operationalRangeValid)
        {
            TechnicalRangeInvalid = !technicalRangeValid;
            TechnicalResolutionInvalid = !technicalResolutionValid;
            OperationalRangeInvalid = !operationalRangeValid;
            KeyboardValue = "";
            UpdateText();
        }
        public void UpdateCursor()
        {
            if (LastKeypress + 2 < DMI.CurrentTime)
            {
                int cur = KeyboardValue.Length;
                if (CursorIndex != cur)
                {
                    CursorIndex = cur;
                    DataArea.UpdateCursor(CursorIndex);
                }
            }
        }
        void UpdateText()
        {
            DataArea.BackgroundColor = Selected ? ColorMediumGrey : ColorDarkGrey;
            DataArea.SetText(CurrentValue, Selected ? Color.Black : (Accepted ? Color.White : ColorGrey));
            if (LabelEchoText != null)
            {
                string text;
                Color color;
                if (TechnicalRangeInvalid || TechnicalResolutionInvalid)
                {
                    text = "++++";
                    color = ColorRed;
                }
                else if (TechnicalCrossCheckInvalid)
                {
                    text = "????";
                    color = ColorRed;
                }
                else if (OperationalRangeInvalid)
                {
                    text = "++++";
                    color = ColorYellow;
                }
                else if (OperationalCrossCheckInvalid)
                {
                    text = "????";
                    color = ColorYellow;
                }
                else
                {
                    text = AcceptedValue;
                    color = Accepted ? Color.White : ColorGrey;
                }
                DataEchoText = new DMIArea.TextPrimitive(new Point(0, 0), color, text, DataEntryWindow.LabelFont);
                // Echo texts are not visible in split screens while a value is being entered, so show the error in the field
                if (DataEntryWindow.IsSplit && (color == ColorRed || color == ColorYellow)) DataArea.SetText(text, color);
            }
            DataArea.UpdateCursor(CursorIndex);
        }
        public void ScaleChanged()
        {
            foreach (DMIButton key in Keyboard.Keys)
                key?.ScaleChanged();
            foreach (var label in Keyboard.KeyLabels)
                label?.ScaleChanged();
            Keyboard.DeleteKey?.ScaleChanged();
            Keyboard.MoreKey.ScaleChanged();
            DataArea.ScaleChanged();
            if (LabelArea != null)
            {
                LabelArea.ScaleChanged();
                DataEchoText.Font = DataEntryWindow.LabelFont;
                SetLabelEchoText();
            }
        }
        void SetLabelEchoText()
        {
            string text = DMIArea.GetSingleLine(Name);
            LabelEchoText = new DMIArea.TextPrimitive(new Point((int)(DataEntryWindow.LabelFont.MeasureString(text) / DMI.Scale), 0), Color.White, text, DataEntryWindow.LabelFont);
        }
        public void HandleKeyPress(string keyname)
        {
            if (keyname != "DEL" && !(Keyboard is DedicateKeyboard) && KeyboardValue.Length >= MaxLength) return;
            LastKeypress = DMI.CurrentTime;
            if (Keyboard is DedicateKeyboard)
            {
                KeyboardValue = keyname;
                CursorIndex = KeyboardValue.Length;
            }
            else if (Keyboard is NumericKeyboard || Keyboard is AlphanumericKeyboard)
            {
                if (keyname == "DEL")
                {
                    KeyboardValue = KeyboardValue.Length > 0 ? KeyboardValue.Substring(0, KeyboardValue.Length - 1) : "";
                    CursorIndex = KeyboardValue.Length;
                }
                else
                {
                    if (CursorIndex >= KeyboardValue.Length || !keyname.Contains(KeyboardValue[KeyboardValue.Length - 1]))
                    {
                        KeyboardValue += keyname[0];
                        CursorIndex = keyname.Length == 1 ? KeyboardValue.Length : KeyboardValue.Length-1;
                    }
                    else
                    {
                        char c = KeyboardValue[KeyboardValue.Length - 1];
                        KeyboardValue = KeyboardValue.Substring(0, KeyboardValue.Length - 1);
                        KeyboardValue += keyname[(keyname.IndexOf(c) + 1) % keyname.Length];
                    }
                }
            }
            CurrentValue = KeyboardValue;
            PreviousValue = "";
            TechnicalRangeInvalid = TechnicalResolutionInvalid = OperationalRangeInvalid = TechnicalCrossCheckInvalid = OperationalCrossCheckInvalid = false;
            SetAccepted(false);
            DataEntryWindow.ValueModified();
        }
    }
    public class DataEntryWindow : DMISubwindow
    {
        string Title;
        int NumPages => (Fields.Count - 1) / 4 + 1;
        // In split screens there is an additional page, where the driver confirms that data entry is complete
        int TotalPages => NumPages + (IsSplit ? 1 : 0);
        bool ConfirmationPage;
        int CurrentPage => ConfirmationPage ? NumPages : ActiveField / 4;
        // If the DMI has physical keys, no field is active (-1) while the driver confirms that data entry is complete
        public int ActiveField;
        public readonly IList<DataEntryField> Fields = new List<DataEntryField>();
        DMIButton[] KeyboardButtons = new DMIButton[12];
        DMIButton NextButton;
        DMIButton PrevButton;
        public readonly DMIYesButton YesButton;
        readonly List<DMIButton> ExtraButtons = new List<DMIButton>();
        // Used only if the DMI has physical keys
        readonly List<DMIButton> ExtraKeys = new List<DMIButton>();
        readonly DMIButton EnterKey;
        readonly DMIButton YesKey;
        readonly DMIButton UpKey;
        readonly DMIButton DownKey;
        bool WaitingCheckResult;
        DMIFieldCheckResult LastCheckResult;
        DMITextLabel DataEntryCompleteLabel;
        public readonly DMIDataEntryDefinition Definition;
        public WindowTextFont LabelFont { get; private set; }
        readonly int FontHeightLabel = 12;
        public class DMIYesButton : DMIButton
        {
            TextPrimitive Yes;
            readonly int FontHeightYes = 12;
            public DMIYesButton(int width, DriverMachineInterface dmi) : base(Viewer.Catalog.GetString("Yes"), true, null, width, 50, dmi, false)
            {
                SetText();
            }
            public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
            {
                DrawRectangle(spriteBatch, drawPosition, 0, 0, Width, Height, Enabled ? ColorMediumGrey : ColorDarkGrey);

                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, Width - 1, 0, 1, Height, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, 0, Width, 1, ColorMediumGrey);
                DrawIntRectangle(spriteBatch, drawPosition, 0, Height - 1, Width, 1, ColorMediumGrey);

                int x = drawPosition.X + (int)Math.Round(Yes.Position.X * Scale);
                int y = drawPosition.Y + (int)Math.Round(Yes.Position.Y * Scale);
                Yes.Draw(spriteBatch, new Point(x, y));
            }
            public override void ScaleChanged()
            {
                base.ScaleChanged();
                SetText();
            }
            void SetText()
            {
                var font = GetFont(FontHeightYes);
                string text = Viewer.Catalog.GetString("Yes");
                Yes = new TextPrimitive(new Point((Width-(int)(font.MeasureString(text)/Scale))/2, (Height-FontHeightYes)/2), Color.Black, text, font);
            }
        }
        public DataEntryWindow(DMIDataEntryDefinition definition, DriverMachineInterface dmi) : base(definition.WindowTitle, definition.FullScreen || definition.Fields.Count > 1, dmi)
        {
            Definition = definition;
            LastCheckResult = definition.CheckResult;
            Title = definition.WindowTitle;
            int i = 0;
            LabelFont = GetFont(FontHeightLabel);
            foreach (var field in Definition.Fields)
            {
                Fields.Add(new DataEntryField(field, i, this, !FullScreen));
                i++;
            }
            if (FullScreen)
            {
                NextButton = new DMIIconButton("NA_17.bmp", "NA_18.2.bmp", Viewer.Catalog.GetString("Next"), true, () => SetPage(CurrentPage + 1), NavigationButtonWidth, NavigationButtonHeight, dmi);
                PrevButton = new DMIIconButton("NA_18.bmp", "NA_19.bmp", Viewer.Catalog.GetString("Previous"), true, () => SetPage(CurrentPage - 1), NavigationButtonWidth, NavigationButtonHeight, dmi);
                DataEntryCompleteLabel = new DMITextLabel(Viewer.Catalog.GetStringFmt("{0} entry complete?", Title), IsSplit ? 306 : 334, 50, dmi);
                YesButton = new DMIYesButton(IsSplit ? 306 : 334, dmi);
                YesButton.PressedAction = () =>
                {
                    bool overrideOperational = YesButton.DelayType;
                    YesButton.DelayType = false;
                    Dictionary<string, string> values = new Dictionary<string, string>();
                    foreach (var field in Fields)
                    {
                        values[field.Name] = field.AcceptedValue;
                    }
                    bool checkPassed = true;
                    foreach (var check in Definition.TechnicalCrossChecks)
                    {
                        var conflict = check.GetConflictingVariables(values);
                        foreach (var name in conflict)
                        {
                            foreach (var field in Fields)
                            {
                                if (field.Name == name)
                                {
                                    checkPassed = false;
                                    field.TechnicalCrossCheckInvalid = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (!checkPassed)
                    {
                        return;
                    }
                    if (!overrideOperational) foreach (var check in Definition.OperationalCrossChecks)
                    {
                        var conflict = check.GetConflictingVariables(values);
                        foreach (var name in conflict)
                        {
                            foreach (var field in Fields)
                            {
                                if (field.Name == name)
                                {
                                    checkPassed = false;
                                    field.OperationalCrossCheckInvalid = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (!checkPassed)
                    {
                        YesButton.DelayType = true;
                        return;
                    }
                    SendData(overrideOperational);
                };
                YesButton.ExtendedSensitiveArea = new Rectangle(0, 50, 0, 0);
                if (IsSoftLayout)
                {
                    YesKey = new DMITextButton(Viewer.Catalog.GetString("Yes"), Viewer.Catalog.GetString("Yes"), true, () => YesButton.PressedAction(), DMISoftKeys.FWidth, DMISoftKeys.FHeight, dmi);
                    UpKey = new DMIIconButton("NA_13.bmp", "NA_15.bmp", Viewer.Catalog.GetString("Previous"), true, () => MoveCursor(-1), DMISoftKeys.HWidth, DMISoftKeys.HHeight, dmi);
                    DownKey = new DMIIconButton("NA_14.bmp", "NA_16.bmp", Viewer.Catalog.GetString("Next"), true, () => MoveCursor(1), DMISoftKeys.HWidth, DMISoftKeys.HHeight, dmi);
                }
                UpdatePageButtons();
            }
            if (IsSoftLayout) EnterKey = new DMIIconButton("NA_20.bmp", "NA_20.bmp", Viewer.Catalog.GetString("Accept"), true, () => FieldSelected(ActiveField), DMISoftKeys.HWidth, DMISoftKeys.H7Height, dmi);
            foreach (var button in Definition.ExtraButtons)
            {
                if (!IsSoftLayout) ExtraButtons.Add(MenuWindow.CreateButton(button, Definition.ExtraButtonWidth, dmi));
                else if (!FullScreen) ExtraButtons.Add(MenuWindow.CreateButton(button, DMISoftKeys.HWidth, dmi, DMISoftKeys.HHeight, 10));
                else
                {
                    ExtraButtons.Add(MenuWindow.CreateButton(button, DMISoftKeys.FWidth, dmi));
                    ExtraKeys.Add(MenuWindow.CreateButton(button, DMISoftKeys.FWidth, dmi));
                }
            }
            PrepareLayout();
            Visible = true;
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            CloseButton.Enabled = Definition.CloseEnabled;
            for (int i = 0; i < ExtraButtons.Count; i++)
            {
                if (ExtraButtons[i] != null) ExtraButtons[i].Enabled = Definition.ExtraButtons[i].Enabled;
            }
            for (int i = 0; i < ExtraKeys.Count; i++)
            {
                if (ExtraKeys[i] != null) ExtraKeys[i].Enabled = Definition.ExtraButtons[i].Enabled;
            }
            var result = Definition.CheckResult;
            if (result != LastCheckResult)
            {
                LastCheckResult = result;
                if (result != null) HandleCheckResult(result);
            }
            base.PrepareFrame(status);
            if (ActiveField >= 0) Fields[ActiveField].UpdateCursor();
            if (EnterKey != null && ActiveField >= 0)
            {
                EnterKey.Enabled = Fields[ActiveField].DataArea.Enabled;
                EnterKey.DelayType = Fields[ActiveField].DataArea.DelayType;
            }
            if (YesKey != null)
            {
                YesKey.Enabled = YesButton.Enabled;
                YesKey.DelayType = YesButton.DelayType;
            }
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            base.Draw(spriteBatch, drawPosition);
            if (!FullScreen || UsesLeftDisplay || IsSplit && !ConfirmationPage) return;
            int center = IsSplit ? 190 : 204;
            int top = IsSplit ? 40 : 100;
            foreach (int i in Enumerable.Range(0, Fields.Count))
            {
                if (Fields[i].HideEcho) continue;
                {
                    var text = Fields[i].LabelEchoText;
                    int x = drawPosition.X + (int)Math.Round((center - text.Position.X - 5) * Scale);
                    int y = drawPosition.Y + (int)Math.Round((top + 2 * i * FontHeightLabel) * Scale);
                    text.Draw(spriteBatch, new Point(x, y));
                }
                {
                    var text = Fields[i].DataEchoText;
                    int x = drawPosition.X + (int)Math.Round((center + 5) * Scale);
                    int y = drawPosition.Y + (int)Math.Round((top + 2 * i * FontHeightLabel) * Scale);
                    text.Draw(spriteBatch, new Point(x, y));
                }
            }
        }
        public override List<DMIEchoText> GetEchoTexts()
        {
            return Fields.Where(field => !field.HideEcho && field.DataEchoText != null).Select(field => new DMIEchoText(field.Name, field.DataEchoText.Text, field.DataEchoText.Color)).ToList();
        }
        public void PrepareLayout()
        {
            List<DMIArea> areas = new List<DMIArea>
            {
                CloseButton
            };
            foreach (int i in Enumerable.Range(0, Fields.Count))
            {
                if (i != ActiveField) Fields[i].SetSelected(false);
            }
            if (ActiveField >= 0) Fields[ActiveField].SetSelected(true);
            if (!FullScreen)
            {
                Fields[0].DataArea.Position = new Point(InputAreaX, 50);
                areas.Add(Fields[0].DataArea);
            }
            else
            {
                if (TotalPages > 1)
                {
                    SetTitle(Title + " (" + (CurrentPage + 1) + "/" + TotalPages + ")");
                    PrevButton.Position = IsSoftLayout ? DMISoftKeys.H(3) : new Point(InputAreaX + 82, 400);
                    NextButton.Position = IsSoftLayout ? DMISoftKeys.H(4) : new Point(InputAreaX + 164, 400);
                    // The same key is used to close the window and to return to the previous page
                    if (IsSoftLayout && CurrentPage > 0) areas.Remove(CloseButton);
                    if (!IsSoftLayout || CurrentPage + 1 < TotalPages) areas.Add(NextButton);
                    if (!IsSoftLayout || CurrentPage > 0) areas.Add(PrevButton);
                }
                if (!UsesLeftDisplay && (!IsSplit || ConfirmationPage))
                {
                    // In split screens, the last row is used by the navigation buttons
                    int y = IsSplit ? 300 : (IsSoftLayout ? 330 : 350);
                    DataEntryCompleteLabel.Position = new Point(0, y);
                    YesButton.Position = new Point(0, y + 50);
                    areas.Add(DataEntryCompleteLabel);
                    areas.Add(YesButton);
                }
                for (int i = 4 * (ActiveField / 4); !ConfirmationPage && i < Fields.Count && i < (4 * (ActiveField / 4 + 1)); i++)
                {
                    Fields[i].LabelArea.Position = new Point(InputAreaX, (i % 4) * 50);
                    Fields[i].DataArea.Position = new Point(InputAreaX + Fields[i].LabelArea.Width, (i % 4) * 50);
                    areas.Add(Fields[i].LabelArea);
                    areas.Add(Fields[i].DataArea);
                }
            }
            if (IsSoftLayout) PrepareSoftKeys(areas);
            for (int i = 0; i < 12; i++)
            {
                KeyboardButtons[i] = null;
            }
            var keyboard = ActiveField >= 0 ? Fields[ActiveField].Keyboard : null;
            for (int i = 0; keyboard != null && i < keyboard.KeysPerPage; i++)
            {
                int key = i + keyboard.CurrentKeyPage * keyboard.KeysPerPage;
                if (key < keyboard.Keys.Count) KeyboardButtons[i] = keyboard.Keys[key];
            }
            if (keyboard != null && keyboard.KeysPerPage < keyboard.MaxKeys) KeyboardButtons[keyboard.MaxKeys - 1] = keyboard.MoreKey;
            for (int i = 0; !ConfirmationPage && i < KeyboardButtons.Length; i++)
            {
                if (KeyboardButtons[i] == null) continue;
                KeyboardButtons[i].Position = IsSoftLayout ? DMISoftKeys.F(i + 1) : new Point(InputAreaX + i % 3 * 102, 200 + 50 * (i / 3));
                areas.Add(KeyboardButtons[i]);
            }
            for (int i = 0; !IsSoftLayout && i < ExtraButtons.Count; i++)
            {
                if (ExtraButtons[i] == null) continue;
                ExtraButtons[i].Position = new Point(InputAreaX + 306 - Definition.ExtraButtonWidth * (ExtraButtons.Count - i), 400);
                areas.Add(ExtraButtons[i]);
            }
            foreach (var area in areas) area.Visible = true;
            SubAreas = areas;
        }
        /// <summary>
        /// Everything can be controlled using the keys around the screen
        /// </summary>
        void PrepareSoftKeys(List<DMIArea> areas)
        {
            void AddKey(DMIArea key, Point position)
            {
                if (key == null) return;
                key.Position = position;
                areas.Add(key);
            }
            if (ActiveField >= 0)
            {
                var keyboard = Fields[ActiveField].Keyboard;
                for (int i = 0; i < keyboard.KeysPerPage; i++)
                {
                    int key = i + keyboard.CurrentKeyPage * keyboard.KeysPerPage;
                    if (key < keyboard.KeyLabels.Count) AddKey(keyboard.KeyLabels[key], new Point(InputAreaX, (FullScreen ? 215 : 165) + DMIKeyLabel.RowHeight * i));
                }
                AddKey(keyboard.DeleteKey, DMISoftKeys.H(2));
                AddKey(EnterKey, DMISoftKeys.H(7));
            }
            else AddKey(YesKey, DMISoftKeys.F(3));
            AddKey(UpKey, DMISoftKeys.H(5));
            AddKey(DownKey, DMISoftKeys.H(6));
            int count = ExtraButtons.Count;
            for (int i = 0; i < count; i++)
            {
                if (!FullScreen)
                {
                    AddKey(ExtraButtons[i], DMISoftKeys.H(Math.Min(5, 7 - count) + i));
                    continue;
                }
                var position = DMISoftKeys.F(10 - count + i);
                AddKey(ExtraButtons[i], new Point(position.X, position.Y - DMISoftKeys.FHeight));
                if (ActiveField < 0) AddKey(ExtraKeys[i], position);
            }
        }
        /// <summary>
        /// Select the previous or the next field. Between the last and the first one, the driver confirms that data entry is complete
        /// </summary>
        void MoveCursor(int direction)
        {
            ActiveField += direction;
            if (ActiveField < -1) ActiveField = Fields.Count - 1;
            else if (ActiveField >= Fields.Count) ActiveField = -1;
            UpdatePageButtons();
            PrepareLayout();
        }
        void SetPage(int page)
        {
            if (page < 0 || page >= TotalPages) return;
            ConfirmationPage = page == NumPages;
            if (!ConfirmationPage) ActiveField = 4 * page;
            UpdatePageButtons();
            PrepareLayout();
        }
        void UpdatePageButtons()
        {
            NextButton.Enabled = CurrentPage + 1 < TotalPages;
            PrevButton.Enabled = CurrentPage > 0;
            if (UpKey != null) UpKey.Enabled = DownKey.Enabled = true;
        }
        /// <summary>
        /// Send all the values to the TCS, which will close the window if they are correct
        /// </summary>
        void SendData(bool skipOperationalCheck)
        {
            var values = new Dictionary<string, string>();
            foreach (var field in Fields)
            {
                values[field.Name] = field.AcceptedValue;
            }
            var action = new DMIDriverAction(DMIDriverActionType.DataEntryComplete) { WindowTitle = Definition.WindowTitle, Values = values, SkipOperationalCheck = skipOperationalCheck };
            if (!DMI.SendDriverAction(action)) DMI.ExitWindow(this);
        }
        /// <summary>
        /// The driver has modified some value, so it has to be accepted again
        /// </summary>
        public void ValueModified()
        {
            WaitingCheckResult = false;
            if (YesButton != null) YesButton.Enabled = false;
            UnlockNavigationButtons();
        }
        void HandleCheckResult(DMIFieldCheckResult result)
        {
            if (!WaitingCheckResult || ActiveField < 0) return;
            var field = Fields[ActiveField];
            if (field.Name != result.Name) return;
            WaitingCheckResult = false;
            field.SetCheckResult(result.TechnicalRangeValid, result.TechnicalResolutionValid, result.OperationalRangeValid);
            if (result.TechnicalRangeValid && result.TechnicalResolutionValid && result.OperationalRangeValid)
            {
                field.SetAccepted(true);
                UnlockNavigationButtons();
                SelectNextField();
            }
            else if (result.TechnicalRangeValid && result.TechnicalResolutionValid)
            {
                // The driver is allowed to overrule the operational check
                field.DataArea.DelayType = true;
                field.DataArea.Enabled = true;
            }
        }
        void SelectNextField()
        {
            ActiveField = ActiveField + 1 < Fields.Count ? ActiveField + 1 : (IsSoftLayout ? -1 : 0);
            YesButton.Enabled = Fields.All(f => f.Accepted);
            ConfirmationPage = IsSplit && YesButton.Enabled;
            UpdatePageButtons();
            PrepareLayout();
        }
        public void FieldSelected(int index)
        {
            var field = Fields[index];
            if (index != ActiveField)
            {
                ActiveField = index;
                PrepareLayout();
                return;
            }
            if (!field.HasValue || WaitingCheckResult) return;
            if (!FullScreen)
            {
                field.SetAccepted(true);
                SendData(false);
            }
            else if (Definition.CheckedByTCS)
            {
                bool skipOperationalCheck = field.DataArea.DelayType;
                foreach (var f in Fields) f.DataArea.Enabled = false;
                NextButton.Enabled = PrevButton.Enabled = YesButton.Enabled = false;
                if (UpKey != null) UpKey.Enabled = DownKey.Enabled = false;
                WaitingCheckResult = true;
                DMI.SendDriverAction(new DMIDriverAction(DMIDriverActionType.ValidateField) { WindowTitle = Definition.WindowTitle, Name = field.Name, Value = field.EnteredValue, SkipOperationalCheck = skipOperationalCheck });
            }
            else
            {
                field.SetAccepted(true);
                SelectNextField();
            }
        }
        public override void ScaleChanged()
        {
            base.ScaleChanged();
            LabelFont = GetFont(FontHeightLabel);
            foreach (DataEntryField field in Fields)
                field.ScaleChanged();
            NextButton?.ScaleChanged();
            PrevButton?.ScaleChanged();
            YesButton?.ScaleChanged();
            DataEntryCompleteLabel?.ScaleChanged();
            foreach (var button in ExtraButtons.Concat(ExtraKeys))
                button?.ScaleChanged();
            EnterKey?.ScaleChanged();
            YesKey?.ScaleChanged();
            UpKey?.ScaleChanged();
            DownKey?.ScaleChanged();
        }
        public void UnlockNavigationButtons()
        {
            foreach (DataEntryField field in Fields)
            {
                field.DataArea.Enabled = true;
                field.DataArea.DelayType = false;
            }
            if (FullScreen)
            {
                UpdatePageButtons();
                YesButton.DelayType = false;
            }
        }
    }

    /// <summary>
    /// Left half of a window that covers the full screen, when the DMI is divided in two displays.
    /// The content is controlled by the right half.
    /// </summary>
    public class LeftHalfWindow : DMIWindow
    {
        const int FontHeight = 12;
        const int TitleHeight = 24;
        const int TextCenterX = 204;
        public readonly DMISubwindow RightWindow;
        readonly DataEntryWindow DataEntry;
        readonly DataEntryWindow.DMIYesButton YesButton;
        List<TextPrimitive> EchoTexts = new List<TextPrimitive>();
        public LeftHalfWindow(DMISubwindow rightWindow, DriverMachineInterface dmi) : base(dmi, 334, 450)
        {
            RightWindow = rightWindow;
            FullScreen = true;
            BackgroundColor = dmi.BlackWhiteTheme ? Color.Black : ColorBackground;
            DataEntry = rightWindow as DataEntryWindow;
            if (DataEntry != null)
            {
                AddToLayout(new DMITextLabel(Viewer.Catalog.GetStringFmt("{0} entry complete?", DataEntry.Definition.WindowTitle), 334, 50, dmi), new Point(0, 350));
                YesButton = new DataEntryWindow.DMIYesButton(334, dmi);
                YesButton.PressedAction = () => DataEntry.YesButton.PressedAction();
                YesButton.ExtendedSensitiveArea = new Rectangle(0, 50, 0, 0);
                AddToLayout(YesButton, new Point(0, 400));
            }
            Visible = true;
        }
        public override void PrepareFrame(ETCSStatus status)
        {
            if (YesButton != null)
            {
                YesButton.Enabled = DataEntry.YesButton.Enabled;
                YesButton.DelayType = DataEntry.YesButton.DelayType;
            }
            var font = GetFont(FontHeight);
            var texts = new List<TextPrimitive>();
            texts.Add(CreateRightAlignedText(GetSingleLine(RightWindow.WindowTitle), Width - 5, TitleHeight / 2f, ColorGrey, font));
            int y = 100;
            foreach (var echo in RightWindow.GetEchoTexts())
            {
                texts.Add(new TextPrimitive(new Point(TextCenterX + 5, y), echo.ValueColor, echo.Value ?? "", font));
                foreach (var line in GetLines(echo.Label, TextCenterX - 10, font))
                {
                    float labelWidth = font.MeasureString(line) / Scale;
                    texts.Add(new TextPrimitive(new Point((int)(TextCenterX - 5 - labelWidth), y), Color.White, line, font));
                    y += 2 * FontHeight;
                }
            }
            EchoTexts = texts;
            base.PrepareFrame(status);
        }
        public override void Draw(SpriteBatch spriteBatch, Point drawPosition)
        {
            if (!Visible) return;
            base.Draw(spriteBatch, drawPosition);
            DrawRectangle(spriteBatch, drawPosition, 0, 0, Width, TitleHeight, Color.Black);
            foreach (var text in EchoTexts) DrawText(spriteBatch, drawPosition, text);
        }
    }
}
