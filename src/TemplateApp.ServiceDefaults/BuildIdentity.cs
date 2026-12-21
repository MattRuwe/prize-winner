using System.Reflection;

namespace TemplateApp.ServiceDefaults;

/// <summary>
/// Which build this process is actually running, for the deploy gate to assert over public ingress.
///
/// <para>
/// <b>The value is read from a file baked into the image, never from an environment variable.</b>
/// That distinction is the whole point. Container Apps sets environment variables when it creates a
/// revision, so an env-var-sourced SHA would report the commit being deployed even if the container
/// were running an older image — which is the exact failure this endpoint exists to catch. A file
/// written during `docker build` can only say what the image says.
/// </para>
///
/// <para>
/// The file is written in the image's final stage rather than compiled in through
/// <c>SourceRevisionId</c>, so a new commit does not invalidate the cached compile layer on every
/// build. It identifies the image, which is what is being verified.
/// </para>
/// </summary>
public static class BuildIdentity
{
    /// <summary>Path the Dockerfile writes the commit to. Absent outside a container image.</summary>
    private const string ShaFilePath = "/app/BUILD_SHA";

    /// <summary>Reported when the build cannot be identified — a local run, or an image built without the argument.</summary>
    public const string Unknown = "unknown";

    private static readonly Lazy<string> Resolved = new(() => ResolveFrom(ShaFilePath), isThreadSafe: true);

    /// <summary>The commit this build was produced from, or <see cref="Unknown"/>.</summary>
    public static string CommitSha => Resolved.Value;

    /// <summary>
    /// The resolution itself, with the path as a parameter so the file arm can be tested. Without
    /// the seam the only covered path is the one where the file is absent, which is the arm that
    /// matters least — the deploy gate rests entirely on the arm that reads it.
    /// </summary>
    internal static string ResolveFrom(string shaFilePath)
    {
        try
        {
            if (File.Exists(shaFilePath))
            {
                var fromFile = File.ReadAllText(shaFilePath).Trim();
                if (IsPlausibleSha(fromFile)) return fromFile;
            }
        }
        catch (IOException)
        {
            // Fall through to the assembly attribute; an unreadable file is not worth failing over.
        }
        catch (UnauthorizedAccessException)
        {
            // Same.
        }

        // Fallback for a local or non-container run: the SDK appends SourceRevisionId to the
        // informational version as "1.2.3+<sha>" when the build supplies one.
        var informational = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.LastIndexOf('+');
            if (plus >= 0 && plus < informational.Length - 1)
            {
                var candidate = informational[(plus + 1)..].Trim();
                if (IsPlausibleSha(candidate)) return candidate;
            }
        }

        return Unknown;
    }

    /// <summary>
    /// A 7–64 character hex string. Guards against reporting whatever happened to be in the file —
    /// an empty build argument writes the literal "unknown", and a truncated write would otherwise
    /// be reported as if it were a real commit and quietly fail every deploy.
    /// </summary>
    internal static bool IsPlausibleSha(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (value.Length is < 7 or > 64) return false;

        foreach (var c in value)
        {
            var isHex = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!isHex) return false;
        }

        return true;
    }
}
