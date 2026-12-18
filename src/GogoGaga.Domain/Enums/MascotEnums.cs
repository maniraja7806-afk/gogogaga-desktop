namespace GogoGaga.Domain.Enums;

public enum EyeStyle
{
    ClassicRound = 0,
    AnimeExpressive = 1,
    CuteCartoon = 2,
    MinimalLed = 3,
    FuturisticRobotic = 4,
    CyberpunkNeon = 5,
    PixelArt = 6,
    GradientGlass = 7,
    Holographic = 8,
    CatInspired = 9,
    OvalMinimalist = 10,
    Mechanical = 11,
    DigitalDisplay = 12,
    GlowingRing = 13,
    Custom = 14
}

public enum CustomEyeShape
{
    Circle = 0,
    Oval = 1,
    Almond = 2,
    RoundedRect = 3,
    Hexagon = 4,
    Diamond = 5,
    CatSlit = 6,
    PixelBlock = 7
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
    Image = 2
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
    Task = 7
}
