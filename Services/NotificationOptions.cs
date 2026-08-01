namespace IncidentRegistrationMvc.Services;

public class NotificationOptions
{
    public const string SectionName = "Notifications";
    public string? AdminEmail { get; set; }
    public int PreventiveMaintenanceReminderDays { get; set; } = 30;
    public int WarrantyReminderDays { get; set; } = 30;
    public SmtpOptions Smtp { get; set; } = new();
    public SmsOptions Sms { get; set; } = new();
}

public class SmtpOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "CareTrack CMMS";
}

public class SmsOptions
{
    public bool Enabled { get; set; }
    public string ProviderUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}
