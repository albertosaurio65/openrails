// COPYRIGHT 2020 by the Open Rails project.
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

using System;
using System.Collections.Generic;

namespace ORTS.Scripting.Api.ETCS
{
    /// <summary>
    /// Current status of ETCS, to be shown in DMI
    /// </summary>
    public class ETCSStatus
    {
        // General status
        /// <summary>
        /// True if the DMI is active and will be shown
        /// </summary>
        public bool DMIActive = true;
        /// <summary>
        /// Current operating level
        /// </summary>
        public Level CurrentLevel;
        /// <summary>
        /// False if the current level is unknown or invalid, so it shall not be displayed
        /// </summary>
        public bool LevelShown = true;
        /// <summary>
        /// Current ETCS supervision mode
        /// </summary>
        public Mode CurrentMode = Mode.FS;
        /// <summary>
        /// If mode is NTC, specific name of the NTC. Not used yet
        /// </summary>
        public string NTCMode;

        /// <summary>
        /// In SN mode, true if the National System provides speed and distance information, to be displayed in the same way as in FS mode
        /// </summary>
        public bool NationalSpeedInformationShown;

        // Speed and distance monitoring
        /// <summary>
        /// True if the speedometer (needle and gauges) are to be shown
        /// </summary>
        public bool SpeedAreaShown = true;
        /// <summary>
        /// Permitted speed to be shown in the circular speed gauge
        /// </summary>
        public float AllowedSpeedMpS;
        /// <summary>
        /// Intervention speed at which brakes will be applied
        /// </summary>
        public float InterventionSpeedMpS;
        /// <summary>
        /// Target speed limit to be displayed, if any
        /// </summary>
        public float? TargetSpeedMpS;
        /// <summary>
        /// Distance to the speed reduction being displayed, if any
        /// </summary>
        public float? TargetDistanceM;
        /// <summary>
        /// Speed at which the train is allowed to approach to a zero target
        /// </summary>
        public float? ReleaseSpeedMpS;
        /// <summary>
        /// Visual indication for the driver to help him follow the braking curve with reduced adheasion conditions.
        /// It is shown as a grey/white square at the top left corner of the DMI while in CSM.
        /// </summary>
        public float? TimeToIndicationS;
        /// <summary>
        /// Visual indication for the driver to help him follow the permitted speed curve.
        /// It is shown as a yellow, orange or red square at the top left corner of the DMI while in TSM.
        /// </summary>
        public float? TimeToPermittedS;
        /// <summary>
        /// Current speed monitoring status, either ceiling speed, target speed or release speed
        /// </summary>
        public Monitor CurrentMonitor;
        /// <summary>
        /// Determines the color of the needle and circular speed gauge, depending on train speed
        /// </summary>
        public SupervisionStatus CurrentSupervisionStatus;

        // Planning information
        /// <summary>
        /// Set to true to display planning area
        /// </summary>
        public bool PlanningAreaShown;
        /// <summary>
        /// List of targets to be shown in the planning area.
        /// First target must be current speed limit, with distance = 0
        /// It will also be used to draw the planning area speed profile (PASP)
        /// </summary>
        public readonly List<PlanningTarget> SpeedTargets = new List<PlanningTarget>();
        /// <summary>
        /// Target with the closest distance to indication.
        /// Its speed limit will be shown in yellow in the planning area
        /// </summary>
        public PlanningTarget? IndicationMarkerTarget;
        /// <summary>
        /// Distance to the point where the monitoring status will change to either TSM or RSM from CSM
        /// Will be shown as a yellow horizontal line in the planning area
        /// </summary>
        public float? IndicationMarkerDistanceM;
        /// <summary>
        /// Gradient of the track ahead of the train, to be shown in planning area
        /// First gradient must be with distance = 0
        /// At the point where the gradient profile ends a target must be inserted with any value, to mark the end of the profile
        /// </summary>
        public readonly List<GradientProfileElement> GradientProfile = new List<GradientProfileElement>();
        /// <summary>
        /// Orders and announcements ahead to be displayed in the planning area
        /// </summary>
        public readonly List<PlanningTrackCondition> PlanningTrackConditions = new List<PlanningTrackCondition>();
        /// <summary>
        /// True if the text message area shall be displayed
        /// </summary>
        public bool TextMessageAreaShown;
        /// <summary>
        /// Legacy variable. Please use TextMessageAreaShown instead
        /// </summary>
        public bool ShowTextMessageArea { get { return TextMessageAreaShown; } set { TextMessageAreaShown = value; } }
        /// <summary>
        /// List of text messages to be displayed in text area. Do not rely on the order, as the DMI will reorder the list.
        /// </summary>
        public readonly List<TextMessage> TextMessages = new List<TextMessage>();

        // Supplementary driving information
        /// <summary>
        /// NID_NTC of the National System in use when level is NTC. Selects the symbol with the abbreviation of the system
        /// </summary>
        public int CurrentNTC;
        /// <summary>
        /// Mode that shall be acknowledged by the driver, if any
        /// </summary>
        public Mode? ModeToAcknowledge;
        /// <summary>
        /// Level transition being announced, if any
        /// </summary>
        public Level? AnnouncedLevel;
        /// <summary>
        /// NID_NTC of the National System being announced when the announced level is NTC
        /// </summary>
        public int AnnouncedNTC;
        /// <summary>
        /// True if the announced level transition shall be acknowledged by the driver
        /// </summary>
        public bool LevelAcknowledgeable;
        /// <summary>
        /// True if the driver has to acknowledge the brake intervention
        /// </summary>
        public bool BrakeAcknowledgeable;
        /// <summary>
        /// False to prevent the DMI from requesting any acknowledgement
        /// </summary>
        public bool AcknowledgementAllowed = true;
        /// <summary>
        /// Set by the DMI while it is requesting an acknowledgement to the driver. May be used to control the light of a physical button
        /// </summary>
        public bool AcknowledgementRequested;
        /// <summary>
        /// State of the physical acknowledgement button, if any
        /// </summary>
        public bool AcknowledgementButtonPressed;
        /// <summary>
        /// Physical key around the screen that is being pressed (F1 to F10, H1 to H7), or null if there is none.
        /// Only used if the DMI has the SoftKeys layout
        /// </summary>
        public string PressedKey;
        /// <summary>
        /// True if the service brake or the emergency brake is commanded
        /// </summary>
        public bool BrakeCommanded;
        /// <summary>
        /// True if the override function is active
        /// </summary>
        public bool OverrideActive;
        /// <summary>
        /// True if reversing is permitted
        /// </summary>
        public bool ReversingPermitted;
        /// <summary>
        /// True if the adhesion factor is "slippery rail"
        /// </summary>
        public bool SlipperyRail;
        /// <summary>
        /// State of the safe radio connection
        /// </summary>
        public RadioConnectionStatus RadioStatus;
        /// <summary>
        /// Geographical position of the train in metres, if known
        /// </summary>
        public double? GeographicalPositionM;
        /// <summary>
        /// Lowest supervised speed within the movement authority, to be shown in LS mode
        /// </summary>
        public float? LowestSupervisedSpeedMpS;
        /// <summary>
        /// Set speed of the cruise control. Shown as a white circle in the speed dial
        /// </summary>
        public float? SetSpeedMpS;
        /// <summary>
        /// True if the driver shall be asked if the track ahead is free
        /// </summary>
        public bool TrackAheadFreeRequested;
        /// <summary>
        /// Number of the TCxx symbols of the track conditions to be shown below the speed dial. 100 is the symbol LX01.
        /// Replace the list instead of modifying it, as it is read from other threads.
        /// </summary>
        public IList<int> ActiveTrackConditions = new List<int>();

        /// <summary>
        /// Set by the DMI if the driver requested to show speed and distance information in this mode (OS, SR or SH).
        /// Shared by all the displays of the cab, as the information may be divided between two of them.
        /// </summary>
        public Mode? SpeedInformationMode;

        // Menus and data entry
        /// <summary>
        /// True if the TCS provides the windows opened from the navigation bar (main, override, data view, special and settings)
        /// </summary>
        public bool NavigationButtonsShown;
        /// <summary>
        /// Window that shall be displayed to the driver. If null, the default window is shown.
        /// A new window is opened every time a different object is assigned.
        /// </summary>
        public DMISubwindowDefinition ActiveSubwindow;
        /// <summary>
        /// Called by the DMI every time the driver performs an action that the TCS has to handle
        /// </summary>
        public Action<DMIDriverAction> DriverActionHandler;
    }

    /// <summary>
    /// Status of the safe radio connection
    /// </summary>
    public enum RadioConnectionStatus
    {
        /// <summary>
        /// Nothing is shown
        /// </summary>
        NoSession,
        /// <summary>
        /// Connection lost or set-up failed
        /// </summary>
        Lost,
        /// <summary>
        /// Connection up
        /// </summary>
        Up
    }

    /// <summary>
    /// Kind of action performed by the driver in the DMI
    /// </summary>
    public enum DMIDriverActionType
    {
        /// <summary>
        /// A button of the navigation bar was pressed. Name is one of main, override, data_view, spec or settings
        /// </summary>
        Navigation,
        /// <summary>
        /// A button defined by the TCS was pressed. Name is the command of the button and Value its argument
        /// </summary>
        Button,
        CloseWindow,
        AcknowledgeMode,
        AcknowledgeLevel,
        AcknowledgeBrake,
        TrackAheadFree,
        /// <summary>
        /// The driver accepted the value of a field. The TCS shall answer assigning CheckResult in the window definition
        /// </summary>
        ValidateField,
        /// <summary>
        /// The driver confirmed all the data in the window
        /// </summary>
        DataEntryComplete
    }

    /// <summary>
    /// Action performed by the driver in the DMI
    /// </summary>
    public class DMIDriverAction
    {
        public readonly DMIDriverActionType Type;
        public string Name = "";
        public string Value = "";
        public string WindowTitle = "";
        /// <summary>
        /// True if the driver decided to overrule the operational checks
        /// </summary>
        public bool SkipOperationalCheck;
        /// <summary>
        /// Values of all the fields in the window
        /// </summary>
        public Dictionary<string, string> Values;
        /// <summary>
        /// In data validation windows, true if the driver selected Yes
        /// </summary>
        public bool? Validated;
        public DMIDriverAction(DMIDriverActionType type)
        {
            Type = type;
        }
    }

    /// <summary>
    /// Monitoring status of ETCS
    /// </summary>
    public enum Monitor
    {
        /// <summary>
        /// No speed restriction ahead, a fixed speed is supervised.
        /// </summary>
        CeilingSpeed,
        /// <summary>
        /// A braking curve is being supervised while approaching a speed target
        /// </summary>
        TargetSpeed,
        /// <summary>
        /// A release speed is supervised while approaching a zero speed target
        /// </summary>
        ReleaseSpeed
    }

    /// <summary>
    /// Controls supervision status of ETCS
    /// </summary>
    public enum SupervisionStatus
    {
        /// <summary>
        /// Grey color. No speed restriction is ahead.
        /// </summary>
        Normal,
        /// <summary>
        /// Yellow color. Next signal is restricted, driver should start decreasing speed.
        /// </summary>
        Indication,
        /// <summary>
        /// Orange color. The locomotive is over the permitted supervision limit.
        /// </summary>
        Overspeed,
        /// <summary>
        /// Orange color. Computer is close to apply brakes, audible warning is played.
        /// </summary>
        Warning,
        /// <summary>
        /// Red color. Train control system intervention speed. Computer has to apply full service or emergency brake to maintain speed restriction.
        /// </summary>
        Intervention
    }

    public enum Level
    {
        N0,
        N1,
        N2,
        N3,
        NTC
    }
    public enum Mode
    {
        FS,
        LS,
        OS,
        SR,
        SH,
        UN,
        PS,
        SL,
        SB,
        TR,
        PT,
        SF,
        IS,
        NP,
        NL,
        SN,
        RV
    }

    public enum TrackConditionType
    {
        Custom,
        LowerPantograph,
        RaisePantograph,
        NeutralSectionAnnouncement,
        EndOfNeutralSection,
        NonStoppingArea,
        RadioHole,
        MagneticShoeInhibition,
        EddyCurrentBrakeInhibition,
        RegenerativeBrakeInhibition,
        OpenAirIntake,
        CloseAirIntake,
        SoundHorn,
        TractionSystemChange,
        // Legacy conditions used in old DMIs
        Tunnel,
        Bridge,
        Station,
        EndOfTrack
    }

    public enum TractionSystem
    {
        NonFitted,
        AC25kV,
        AC15kV,
        DC3000V,
        DC1500V,
        DC750V
    }

    public struct PlanningTrackCondition
    {
        public readonly TrackConditionType Type;
        public float DistanceToTrainM;
        public readonly bool YellowColour;
        public TractionSystem? TractionSystem;

        public PlanningTrackCondition(TrackConditionType type, bool isYellowColour, float distanceToTrainM)
        {
            DistanceToTrainM = distanceToTrainM;
            Type = type;
            YellowColour = isYellowColour;
            TractionSystem = null;
        }

        public PlanningTrackCondition(TractionSystem tractionSystem, bool isYellowColour, float distanceToTrainM)
        {
            DistanceToTrainM = distanceToTrainM;
            Type = TrackConditionType.TractionSystemChange;
            YellowColour = isYellowColour;
            TractionSystem = tractionSystem;
        }
    }

    public struct PlanningTarget
    {
        public float DistanceToTrainM;
        public readonly float TargetSpeedMpS;
        public PlanningTarget(float distanceToTrainM, float targetSpeedMpS)
        {
            DistanceToTrainM = distanceToTrainM;
            TargetSpeedMpS = targetSpeedMpS;
        }
    }
    public struct GradientProfileElement
    {
        public float DistanceToTrainM;
        public int GradientPerMille;
        public GradientProfileElement(float distanceToTrainM, int gradientPerMille)
        {
            DistanceToTrainM = distanceToTrainM;
            GradientPerMille = gradientPerMille;
        }
    }
    /// <summary>
    /// Defines a text message to be shown in DMI
    /// </summary>
    public struct TextMessage : IEquatable<TextMessage>
    {
        /// <summary>
        /// Text to show
        /// </summary>
        public readonly string Text;
        /// <summary>
        /// Defines the priority of the message
        /// </summary>
        public readonly bool FirstGroup;
        /// <summary>
        /// Timestamp in seconds of the message
        /// </summary>
        public float TimestampS;
        /// <summary>
        /// True if it needs acknowledgement from the driver
        /// </summary>
        public bool Acknowledgeable;
        /// <summary>
        /// Will be set by the DMI if the driver acknowledges the message
        /// </summary>
        public bool Acknowledged;
        /// <summary>
        /// Internally used by the DMI to determine if it shall inform the driver about the reception
        /// </summary>
        public bool Displayed;
        public TextMessage(string text, float timestampS, bool firstGroup = false, bool acknowledgeable = false)
        {
            Text = text;
            TimestampS = timestampS;
            FirstGroup = firstGroup;
            Acknowledgeable = acknowledgeable;
            Acknowledged = false;
            Displayed = false;
        }
        public bool Equals(TextMessage o)
        {
            return o.Text == Text && o.TimestampS == TimestampS;
        }
    }
    public abstract class DMIButtonDefinition
    {
        public readonly string ConfirmerCaption;
        public bool Enabled;
        /// <summary>
        /// Identifies the button in the action sent to the TCS
        /// </summary>
        public string Command = "";
        /// <summary>
        /// Argument sent to the TCS together with the command
        /// </summary>
        public string Argument = "";
        /// <summary>
        /// The button has to be pressed for 2 seconds
        /// </summary>
        public bool DelayType;
        public DMIButtonDefinition(string confirmerCaption, bool enabled)
        {
            ConfirmerCaption = confirmerCaption;
            Enabled = enabled;
        }
    }
    public class DMITextButtonDefinition : DMIButtonDefinition
    {
        public readonly string Label;
        public DMITextButtonDefinition(string label, string confirmerCaption, bool enabled) : base(confirmerCaption, enabled)
        {
            Label = label;
        }
    }
    public class DMIIconButtonDefinition : DMIButtonDefinition
    {
        public readonly string EnabledIconName;
        public readonly string DisabledIconName;
        public DMIIconButtonDefinition(string iconName, string confirmerCaption, bool enabled) : base(confirmerCaption, enabled)
        {
            EnabledIconName = iconName;
            DisabledIconName = iconName;
        }
        public DMIIconButtonDefinition(string enabledIconName, string disabledIconName, string confirmerCaption, bool enabled) : base(confirmerCaption, enabled)
        {
            EnabledIconName = enabledIconName;
            DisabledIconName = disabledIconName;
        }
    }
    public abstract class DMISubwindowDefinition
    {
        public readonly string WindowTitle;
        /// <summary>
        /// True if the driver is allowed to close the window
        /// </summary>
        public bool CloseEnabled = true;
        public DMISubwindowDefinition(string title)
        {
            WindowTitle = title;
        }
    }
    public class DMIMenuWindowDefinition : DMISubwindowDefinition
    {
        /// <summary>
        /// List of buttons to show in the window. Made public to enable or disable buttons
        /// while the window is shown.
        /// </summary>
        public readonly List<DMIButtonDefinition> Buttons;
        /// <summary>
        /// True to show an hourglass in the title of the window
        /// </summary>
        public bool HourGlass;
        public DMIMenuWindowDefinition(string windowTitle, List<DMIButtonDefinition> buttons) : base(windowTitle)
        {
            Buttons = buttons;
        }
    }
    public struct DMIDataEntryValue
    {
        public string Name;
        public string Value;
        public DMIKeyboard Keyboard;
        public DMIVariableCheck TechnicalResolutionCheck;
        public DMIVariableCheck TechnicalRangeCheck;
        public DMIVariableCheck OperationalRangeCheck;
        /// <summary>
        /// Do not repeat the value of this field in the left part of the window
        /// </summary>
        public bool HideEcho;
    }
    public class DMIKeyboard
    {
        public enum KeyboardType
        {
            Numeric,
            EnhancedNumeric,
            Alphanumeric,
            Dedicate
        }
        public KeyboardType Type;
        public readonly List<string> KeyLabels;
        public DMIKeyboard(List<string> keyLabels)
        {
            KeyLabels = keyLabels;
            Type = KeyboardType.Dedicate;
        }
        public DMIKeyboard(KeyboardType type)
        {
            Type = type;
        }
    }
    public struct DMIVariableCheck
    {
        public Func<string, bool> IsValid;
    }
    public struct DMIVariableCrossCheck
    {
        public Func<Dictionary<string, string>, List<string>> GetConflictingVariables;
    }
    /// <summary>
    /// Result of the checks performed by the TCS to the value of a field
    /// </summary>
    public class DMIFieldCheckResult
    {
        public string Name;
        public bool TechnicalRangeValid;
        public bool TechnicalResolutionValid;
        public bool OperationalRangeValid;
    }
    public class DMIDataEntryDefinition : DMISubwindowDefinition
    {
        /// <summary>
        /// True if the values of the fields are checked by the TCS, using ValidateField and CheckResult
        /// </summary>
        public bool CheckedByTCS;
        /// <summary>
        /// Additional buttons, to be shown at the bottom right corner of the window. The last one is at the right
        /// </summary>
        public readonly List<DMIButtonDefinition> ExtraButtons = new List<DMIButtonDefinition>();
        /// <summary>
        /// Width of the additional buttons in cells
        /// </summary>
        public int ExtraButtonWidth = 82;
        /// <summary>
        /// Result of the last check requested by the DMI. A new object has to be assigned every time
        /// </summary>
        public DMIFieldCheckResult CheckResult;
        public readonly List<DMIDataEntryValue> Fields;
        public readonly List<DMIVariableCrossCheck> TechnicalCrossChecks;
        public readonly List<DMIVariableCrossCheck> OperationalCrossChecks;
        public readonly bool FullScreen;
        public DMIDataEntryDefinition(string windowTitle, List<DMIDataEntryValue> fields, bool fullscreen, List<DMIVariableCrossCheck> technicalCrossChecks = null, List<DMIVariableCrossCheck> operationalCrossChecks = null) : base(windowTitle)
        {
            Fields = fields;
            FullScreen = fullscreen;
            TechnicalCrossChecks = technicalCrossChecks;
            OperationalCrossChecks = operationalCrossChecks;
            if (TechnicalCrossChecks == null) TechnicalCrossChecks = new List<DMIVariableCrossCheck>();
            if (OperationalCrossChecks == null) OperationalCrossChecks = new List<DMIVariableCrossCheck>();
        }
    }
    /// <summary>
    /// Window where the driver has to validate the data entered before
    /// </summary>
    public class DMIDataValidationDefinition : DMISubwindowDefinition
    {
        public readonly List<KeyValuePair<string, string>> Values;
        public DMIDataValidationDefinition(string windowTitle, List<KeyValuePair<string, string>> values) : base(windowTitle)
        {
            Values = values;
        }
    }
    /// <summary>
    /// Window that shows a list of data to the driver
    /// </summary>
    public class DMIDataViewDefinition : DMISubwindowDefinition
    {
        public readonly List<KeyValuePair<string, string>> Values;
        public DMIDataViewDefinition(string windowTitle, List<KeyValuePair<string, string>> values) : base(windowTitle)
        {
            Values = values;
        }
    }
}
