using System.Text.RegularExpressions;

namespace AddonForge.Core.Versioning;

/// <summary>
/// Picks which tag of a published image counts as "the latest version" to
/// track, out of everything IContainerRegistryClient.ListTagsAsync returns -
/// a repository's tags are a much noisier mix than git's own tags: a moving
/// alias like "latest"/"edge"/"nightly" sits right alongside real, immutable
/// version tags, and the same version can appear more than once under
/// build-variant suffixes (e.g. "v1.6.3" and "v1.6.3-debian" published side
/// by side). Only a tag that parses as a semver-ish version at all is
/// considered - the "recommended" reading given for tracking an image
/// (Docker/OCI has no equivalent of git's own annotated-tag/release concept
/// to lean on instead).
/// </summary>
public static class ImageTagPicker
{
    /// <summary>
    /// A whole tag segment marking a pre-release: "-beta", "-rc.2", "-b1"
    /// (NPMPlus's date tags use "-bN" for betas and "-rN" for releases).
    /// Matched per segment so a build-variant suffix like "-debian" or
    /// "-alpine" never counts.
    /// </summary>
    private static readonly Regex PrereleasePattern = new(
        @"(?:^|[-.+_])(?:alpha|beta|rc|pre|preview|dev|nightly|canary|a|b)\.?\d*(?=$|[-.+_])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool IsPrerelease(string tag) => PrereleasePattern.IsMatch(tag);

    /// <summary>
    /// Pre-releases are skipped - only a repo that has published nothing
    /// but pre-releases falls back to picking among them, rather than
    /// never reporting a version at all.
    /// </summary>
    public static string? PickLatest(IEnumerable<string> tags)
    {
        var all = tags.ToList();
        return PickHighest(all.Where(t => !IsPrerelease(t))) ?? PickHighest(all);
    }

    private static string? PickHighest(IEnumerable<string> tags)
    {
        string? best = null;
        Version? bestVersion = null;

        foreach (var tag in tags)
        {
            if (!VersionComparer.TryParseVersion(tag, out var version))
            {
                continue;
            }

            // On a tie (the same version under different build-variant
            // suffixes), prefer the plain tag - it's the more likely default
            // a user expects addon-forge to have picked over a decorated one.
            var isBetter = bestVersion is null || version > bestVersion ||
                           (version == bestVersion && best is not null && !tag.Contains('-') && best.Contains('-'));

            if (isBetter)
            {
                best = tag;
                bestVersion = version;
            }
        }

        return best;
    }
}
