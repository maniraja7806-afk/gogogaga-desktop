namespace GogoGaga.Core.Configuration;

public static class AppPaths
{
    public static string DataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GogoGaga");

    public static string DatabasePath => Path.Combine(DataRoot, "gogogaga.db");
    public static string LogsDirectory => Path.Combine(DataRoot, "logs");
    public static string ClipboardImagesDirectory => Path.Combine(DataRoot, "clipboard_images");
    public static string DropInboxDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads",
        "GogoGaga Drop");
    public static string ScreenshotsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "GogoGaga");
    public static string RecordingsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "GogoGaga");

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ClipboardImagesDirectory);
        Directory.CreateDirectory(DropInboxDirectory);
        Directory.CreateDirectory(ScreenshotsDirectory);
        Directory.CreateDirectory(RecordingsDirectory);
    }
}
