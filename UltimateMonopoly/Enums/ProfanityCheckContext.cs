namespace UltimateMonopoly.Enums;

/// <summary>Where a profanity check ran — logged with every block/mask so tuning can see the source.</summary>
public enum ProfanityCheckContext
{
    Username,
    DisplayName,
    Message,
    BugReport,
    Contact
}
