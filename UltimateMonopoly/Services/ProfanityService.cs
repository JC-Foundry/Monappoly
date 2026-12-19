using JC.Content.Helpers;
using JC.Content.Moderation.Enums;
using JC.Content.Moderation.Models;
using JC.Content.Moderation.Services;
using JC.Core.Models;
using UltimateMonopoly.Enums;
using UltimateMonopoly.Helpers;
using UltimateMonopoly.Models.ViewModels;
using UltimateMonopoly.Services.Cache;

namespace UltimateMonopoly.Services;

/// <summary>
/// The app's content-safety gate (v1-roadmap B1). Two separate policies:
/// <list type="bullet">
/// <item>Profanity — JC.Content moderation (curated + bundled terms, evasion-aware, confidence-scored). Usernames
/// are blocked; every other user text is masked rather than rejected.</item>
/// <item>Reserved names — the DB-backed <see cref="BlockedWordsCacheService"/> list ("admin", "system", …), which
/// stops impersonation in usernames and display names. Kept app-side: JC.Content never blocks a match inside a
/// longer word ("superadmin"), and its terms are global, so they would also hit free text like bug reports.</item>
/// </list>
/// All checked text is normalised first (invisible characters, lone surrogates, Unicode composition), and that
/// normalised form is what callers store.
/// </summary>
public class ProfanityService
{
    private readonly ProfanityModerator _moderator;
    private readonly ProfanityMasker _masker;
    private readonly BlockedWordsCacheService _blockedWords;
    private readonly IUserInfo _userInfo;
    private readonly ILogger<ProfanityService> _logger;

    public ProfanityService(ProfanityModerator moderator,
        ProfanityMasker masker,
        BlockedWordsCacheService blockedWords,
        IUserInfo userInfo,
        ILogger<ProfanityService> logger)
    {
        _moderator = moderator;
        _masker = masker;
        _blockedWords = blockedWords;
        _userInfo = userInfo;
        _logger = logger;
    }

    /// <summary>
    /// Registration gate: a username is rejected for a reserved name or for profanity at the registered level
    /// (Safe). Matches inside a longer word never block — accepted under-blocking; admins can rename.
    /// </summary>
    public async Task<ProfanityResult> CheckUsername(string? username)
    {
        var input = NormalisationHelper.Normalise(username);
        if (string.IsNullOrWhiteSpace(input))
            return ProfanityResult.Clean;

        var reserved = await FindReservedName(input, ProfanityCheckContext.Username);
        if (reserved != null)
            return new ProfanityResult(true, reserved, ProfanitySource.ReservedName);

        var result = _moderator.Analyse(input);
        if (!result.ShouldBlock)
            return ProfanityResult.Clean;

        _logger.LogWarning("Profanity blocked in {Context} for user {UserId} at {Level}: {Matches}",
            ProfanityCheckContext.Username, _userInfo.UserId, result.Level, Describe(result));
        return new ProfanityResult(true, result.CountedMatches.First().MatchedText, ProfanitySource.Moderation);
    }

    /// <summary>
    /// The reserved term <paramref name="input"/> contains, or null. Substring-matched against the normalised
    /// form, so separators, leetspeak and padding ("Sys.Adm1n", "superadmin") don't slip past.
    /// </summary>
    public async Task<string?> FindReservedName(string? input, ProfanityCheckContext context)
    {
        var normalised = ProfanityNormaliser.Normalise(input);
        if (normalised.Length == 0)
            return null;

        var blocked = await _blockedWords.GetBlockedWords();
        var term = blocked.FirstOrDefault(t => t.Length > 0 && normalised.Contains(t, StringComparison.Ordinal));

        if (term != null)
            _logger.LogInformation("Reserved name '{Term}' blocked in {Context} for user {UserId}",
                term, context, _userInfo.UserId);

        return term;
    }

    /// <summary>
    /// Normalises <paramref name="input"/> and masks any profanity at the registered level (Safe) or
    /// <paramref name="level"/>. Returns the text to store — normalised, and masked where needed.
    /// </summary>
    public string? Mask(string? input, ProfanityCheckContext context, ProfanityLevel? level = null)
        => Rewrite(input, context, text => _masker.AnalyseAndMask(text, level: level));

    /// <summary>
    /// As <see cref="Mask"/>, but each match becomes <c>[Removed]</c> rather than <c>****</c> — for text that ends
    /// up as Markdown (bug reports → GitHub issues), where a run of asterisks is emphasis syntax and a line holding
    /// only a masked word renders as a horizontal rule.
    /// </summary>
    public string? Tag(string? input, ProfanityCheckContext context, ProfanityLevel? level = null)
        => Rewrite(input, context, text => _masker.AnalyseAndTag(text, ProfanityMasker.GenericTag, level));

    private string? Rewrite(string? input, ProfanityCheckContext context,
        Func<string, ProfanityModerationMaskResult> rewrite)
    {
        var normalised = NormalisationHelper.Normalise(input);
        if (string.IsNullOrWhiteSpace(normalised))
            return normalised;

        var result = rewrite(normalised);
        if (result.ModerationResult.ShouldBlock)
            _logger.LogInformation("Profanity rewritten in {Context} for user {UserId} at {Level}: {Matches}",
                context, _userInfo.UserId, result.ModerationResult.Level, Describe(result.ModerationResult));

        return result.UpdatedContent ?? normalised;
    }

    // Only the matches that counted, each with its short surrounding snippet — never the whole text, so
    // messages and contact emails stay out of the logs.
    private static string Describe(ProfanityModerationResult result)
        => string.Join("; ", result.CountedMatches.Select(m =>
            $"{m.TermId} ({m.Severity}, {m.ConfidenceScore}%) \"{m.Context}\""));
}
