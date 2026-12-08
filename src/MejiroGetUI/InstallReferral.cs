namespace MejiroGetUI
{
    /// <summary>
    /// Where an install/update operation was triggered from. This enum used to live in the
    /// (removed) telemetry project and was only consumed by the telemetry handler; the UI's
    /// operation entry points still pass it around, so it is kept here as plain UI state.
    /// </summary>
    public enum TEL_InstallReferral
    {
        DIRECT_SEARCH,
        FROM_BUNDLE,
        ALREADY_INSTALLED,
    }
}
