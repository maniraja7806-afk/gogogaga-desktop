namespace GogoGaga.Domain.Enums;

public enum EyeStyle
{
    Vayli = 0,
    Bubble = 1,
    Honey = 2,
    Jade = 3,
    Galaxy = 4,
    Neon = 5,
    Anime = 6,
    Pixel = 7,
    Cyber = 8,
    Crystal = 9,
    Heart = 10,
    Flame = 11,
    Ocean = 12,
    Shadow = 13
}

public enum CustomEyeShape
{
    Auto = 0,
    Pill = 1,
    Circle = 2,
    Oval = 3,
    Almond = 4,
    RoundedRect = 5,
    Hexagon = 6,
    CatSlit = 7
}

public enum MascotExpression
{
    Neutral = 0,
    Happy = 1,
    Excited = 2,
    Curious = 3,
    Surprised = 4,
    Confused = 5,
    Sleepy = 6,
    Thinking = 7,
    Focused = 8,
    Relaxed = 9,
    Sad = 10,
    Angry = 11,
    Playful = 12,
    Loading = 13,
    Downloading = 14,
    MusicListening = 15,
    NotificationReaction = 16
}

public enum MascotSkin
{
    Cute = 0,
    Minimal = 1,
    Futuristic = 2,
    Robot = 3,
    Neon = 4,
    Cyber = 5,
    Professional = 6,
    Playful = 7,
    Custom = 8
}

public enum IslandMode
{
    Compact = 0,
    Expanded = 1,
    Dashboard = 2
}

public enum AppThemeMode
{
    Dark = 0,
    Light = 1
}

public enum ClipboardEntryType
{
    Text = 0,
    Link = 1,
    Image = 2,
    RichText = 3,
    Files = 4
}

public enum ReminderRecurrence
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public enum RepeatMode
{
    Off = 0,
    All = 1,
    One = 2
}

public enum TransferDirection
{
    Upload = 0,
    Download = 1
}

public enum TransferStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4
}

public enum NotificationCategory
{
    System = 0,
    Timer = 1,
    Reminder = 2,
    FileTransfer = 3,
    Download = 4,
    Music = 5,
    Clipboard = 6,
    Task = 7,
    Application = 8,
    Battery = 9,
    Performance = 10,
    Calendar = 11
}

public enum NotchShapePreset
{
    Default = 0,
    Compact = 1,
    Wide = 2,
    Circular = 3,
    Minimal = 4,
    Dynamic = 5
}

public enum NotchRestingLayout
{
    EyesOnly = 0,
    Corners = 1,
    Centered = 2,
    ClockOnly = 3,
    Custom = 4
}

public enum NotchOpenTrigger
{
    Hover = 0,
    Click = 1
}

public enum DisplaySelectionMode
{
    Primary = 0,
    Secondary = 1,
    All = 2,
    FollowActive = 3
}

public enum NotchVisibilityMode
{
    Always = 0,
    Smart = 1,
    Minimal = 2,
    Hidden = 3
}

public enum NotchVisualStyle
{
    Island = 0,
    Notch = 1,
    Line = 2
}

public enum EdgeLightEffect
{
    Comet = 0,
    TwinComets = 1,
    Breathe = 2,
    Rainbow = 3,
    RunningBorder = 4,
    Aurora = 5,
    NeonPulse = 6,
    ColorCycle = 7,
    Sparkle = 8,
    GradientFlow = 9,
    Wave = 10,
    Scanner = 11,
    StaticGlow = 12,
    ColorBreathing = 13
}

public enum EdgeLightSpeed
{
    Slow = 0,
    Normal = 1,
    Fast = 2,
    VeryFast = 3
}

public enum EdgeLightTrigger
{
    Always = 0,
    EventsAndHover = 1,
    Hover = 2,
    Interaction = 3,
    Activity = 4
}

public enum IslandMonitorLayout
{
    None = 0,
    CpuRam = 1,
    CpuRamDisk = 2,
    CpuRamWifi = 3,
    BatteryVolume = 4,
    Custom = 5,
    FullPreview = 6
}

public enum MascotPersonality
{
    Calm = 0,
    Playful = 1,
    Curious = 2,
    Professional = 3,
    Energetic = 4,
    Sleepy = 5
}

public enum AppUsageCategory
{
    Neutral = 0,
    Productive = 1,
    Distracting = 2
}

public enum PowerOptimizationMode
{
    Balanced = 0,
    Performance = 1,
    BatterySaver = 2
}

public enum FileExpirationPolicy
{
    Never = 0,
    OneHour = 1,
    SixHours = 2,
    TwentyFourHours = 3,
    SevenDays = 4,
    Custom = 5
}

public enum MiniWidgetType
{
    DigitalClock = 0,
    WorldClock = 1,
    CpuMonitor = 2,
    MemoryMonitor = 3,
    DiskMonitor = 4,
    WifiMonitor = 5,
    Battery = 6,
    Volume = 7,
    Calendar = 8,
    FocusTimer = 9,
    Stopwatch = 10,
    Weather = 11,
    MusicPlayer = 12,
    QuickNotes = 13,
    Clipboard = 14,
    NetworkSpeed = 15,
    SystemUptime = 16,
    UpcomingReminders = 17
}

public enum EyeMovementPreset
{
    Natural = 0,
    Expressive = 1,
    Calm = 2,
    Custom = 3
}

public enum SnapStrength
{
    Off = 0,
    Gentle = 1,
    Normal = 2,
    Magnetic = 3
}

public enum CompactNotchMode
{
    VerticalMascot = 0,
    HorizontalStatus = 1
}

public enum MediaControlMode
{
    ExternalSystemMedia = 0,
    InternalPlayer = 1
}

public enum MessageBannerPosition
{
    TopCenter = 0,
    BelowNotch = 1,
    TopRight = 2,
    BottomRight = 3
}

public enum MessageBannerStyle
{
    Minimal = 0,
    Accent = 1,
    SubtleGlow = 2
}

public enum AlertPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

public enum AlertBehaviorMode
{
    NotchAndBanner = 0,
    ExpandedNotchOnly = 1,
    SilentLog = 2
}

public enum CompactDisplayContentMode
{
    MascotEyes = 0,
    SystemStatus = 1
}
