namespace CrippledToe.Alerts.Push;

/// <summary>Firebase Cloud Messaging settings, bound from <c>Push:Fcm</c>. Push stays off until both are set.</summary>
public sealed class FcmOptions
{
    public const string SectionName = "Push:Fcm";

    /// <summary>The Firebase project id, e.g. <c>crippled-toe</c>.</summary>
    public string? ProjectId { get; set; }

    /// <summary>Path to the Firebase service account key (JSON). Keep it outside the repo.</summary>
    public string? CredentialsFile { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ProjectId) && !string.IsNullOrWhiteSpace(CredentialsFile);
}
