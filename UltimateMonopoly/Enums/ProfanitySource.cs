namespace UltimateMonopoly.Enums;

/// <summary>Which check flagged the input — for the friendly error surface and the audit trail.</summary>
public enum ProfanitySource
{
    None,

    /// <summary>JC.Content profanity moderation.</summary>
    Moderation,

    /// <summary>The app's reserved-name list (BlockedWords) — impersonation terms like "admin", not profanity.</summary>
    ReservedName
}
