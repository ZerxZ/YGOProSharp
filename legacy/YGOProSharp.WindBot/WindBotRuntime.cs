namespace WindBot;

public static class WindBotRuntime
{
    private static BotRuntime Runtime => BotRuntime.Current;
    public static Random Random => Runtime.Random;
    public static bool UsePreErrataEffects => Runtime.UsePreErrataEffects;
    public static bool ServerMode { get => Runtime.ServerMode; internal set => Runtime.ServerMode = value; }
    public static string Locale { get => Runtime.Locale; set => Runtime.Locale = value; }
    public static int ChatIntervalMilliseconds { get => Runtime.ChatIntervalMilliseconds; set => Runtime.ChatIntervalMilliseconds = value; }
    public static int DuelStartChatDelayMilliseconds { get => Runtime.DuelStartChatDelayMilliseconds; set => Runtime.DuelStartChatDelayMilliseconds = value; }
    public static int MaxQueuedChatMessages { get => Runtime.MaxQueuedChatMessages; set => Runtime.MaxQueuedChatMessages = value; }

    /// <summary>为直接构造的旧版客户端配置默认运行时。服务实例使用独立配置。</summary>
    public static void Configure(WindBotRuntimeOptions options) => BotRuntime.Default.Configure(options);

    public static FileStream ReadFile(string directory, string filename, string extension)
    {
        if (string.IsNullOrWhiteSpace(filename))
            throw new FileNotFoundException("Resource filename cannot be empty.", filename);

        string path = ResolveResourcePath(directory, filename, extension);
        return new FileStream(path, FileMode.Open, FileAccess.Read);
    }

    private static string ResolveResourcePath(string directory, string filename, string extension)
    {
        if (filename.Contains("..", StringComparison.Ordinal))
            throw new ArgumentException($"Unsafe resource filename '{filename}'.", nameof(filename));

        string expectedExt = "." + extension;
        if (Path.IsPathRooted(filename))
        {
            if (string.Equals(Path.GetExtension(filename), expectedExt, StringComparison.OrdinalIgnoreCase) && File.Exists(filename))
                return filename;
            throw new FileNotFoundException($"Rooted WindBot resource '{filename}' was not found or has unexpected extension.", filename);
        }

        if (filename.IndexOfAny(['/', '\\', ':']) >= 0)
            throw new ArgumentException($"Unsafe relative resource filename '{filename}'.", nameof(filename));

        string tryFilename = filename.EndsWith(expectedExt, StringComparison.OrdinalIgnoreCase)
            ? filename
            : filename + expectedExt;
        string[] relativeCandidates =
        [
            Path.Combine(directory, tryFilename),
            Path.Combine("Data", "WindBot", directory, tryFilename),
            Path.Combine("Deck", tryFilename),
            Path.Combine("windbot", directory, tryFilename),
            Path.Combine("windbot", "windbot", directory, tryFilename)
        ];

        foreach (string candidate in relativeCandidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        string baseDir = AppContext.BaseDirectory;
        string[] baseCandidates =
        [
            Path.Combine(baseDir, directory, tryFilename),
            Path.Combine(baseDir, "Data", "WindBot", directory, tryFilename),
            Path.Combine(baseDir, "windbot", directory, tryFilename),
            Path.Combine(baseDir, "windbot", "windbot", directory, tryFilename)
        ];

        foreach (string candidate in baseCandidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return relativeCandidates[0];
    }
}
