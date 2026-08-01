using System.Net;
using System.Net.Mail;
using System.Text;
using IncidentRegistrationMvc.Models;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using IncidentRegistrationMvc.Data;

namespace IncidentRegistrationMvc.Services;

public sealed class NotificationSender : INotificationSender
{
    private readonly NotificationOptions _options;
    private readonly ILogger<NotificationSender> _logger;
    private readonly ApplicationDbContext _db;

    public NotificationSender(IOptions<NotificationOptions> options, ILogger<NotificationSender> logger, ApplicationDbContext db)
    {
        _options = options.Value;
        _logger = logger;
        _db = db;
    }

    public Task SendNewReportAsync(FormResponse report, IEnumerable<string> recipients, string reportUrl)
    {
        string body = $"""
            <h2>New maintenance report #{WebUtility.HtmlEncode(report.ResponseId)}</h2>
            <table>
            <tr><td><strong>Machine</strong></td><td>{H(report.EchoMachine ?? report.Device)}</td></tr>
            <tr><td><strong>Department</strong></td><td>{H(report.Type)}</td></tr>
            <tr><td><strong>Reporter</strong></td><td>{H(report.ReporterName)}</td></tr>
            <tr><td><strong>Date/time</strong></td><td>{report.CreatedOn:dd MMM yyyy HH:mm}</td></tr>
            <tr><td><strong>Issue</strong></td><td>{H(report.Description)}</td></tr>
            <tr><td><strong>Priority</strong></td><td>{H(report.Priority)}</td></tr>
            </table><p><a href="{H(reportUrl)}">View report in the admin dashboard</a></p>
            """;
        return SendEmailAsync(report.ClientId, "New Report", recipients,
            $"New report #{report.ResponseId} – {report.Priority}", body, report.Id, null);
    }

    public Task SendReportStatusChangedAsync(FormResponse report, string oldStatus, IEnumerable<string> recipients, string reportUrl) =>
        SendEmailAsync(report.ClientId, "Report Status Changed", recipients, $"Report #{report.ResponseId} status changed",
            $"<p>Report #{H(report.ResponseId)} changed from <strong>{H(oldStatus)}</strong> to <strong>{H(report.ResolvedStatus)}</strong>.</p><p><a href=\"{H(reportUrl)}\">View report</a></p>",
            report.Id, null);

    public Task SendMaintenanceReminderAsync(LocationMachineMaster machine, IEnumerable<string> recipients, string subject, string message) =>
        SendEmailAsync(machine.ClientId, GetReminderType(subject), recipients, subject,
            $"<p>{H(message)}</p><p><strong>Machine:</strong> {H(machine.EchoMachine)}<br/><strong>Clinical Engineering #:</strong> {H(machine.ClinicalEngNumber)}<br/><strong>Location:</strong> {H(machine.Location)}</p>",
            null, machine.Id);

    private async Task SendEmailAsync(int clientId, string notificationType, IEnumerable<string> recipients,
        string subject, string html, int? formResponseId, int? machineId)
    {
        string[] addresses = recipients.Append(_options.AdminEmail ?? string.Empty)
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (string address in addresses)
        {
            EmailDeliveryLog log = new()
            {
                ClientId = clientId,
                NotificationType = notificationType,
                FromAddress = _options.Smtp.FromAddress,
                ToAddress = address,
                Subject = subject,
                Body = html,
                DeliveryStatus = _options.Smtp.Enabled ? "Pending" : "Skipped",
                FormResponseId = formResponseId,
                LocationMachineMasterId = machineId,
                ErrorMessage = _options.Smtp.Enabled ? null : "SMTP delivery is disabled in configuration."
            };
            _db.EmailDeliveryLogs.Add(log);
            await _db.SaveChangesAsync();

            if (!_options.Smtp.Enabled) continue;
            try
            {
                log.AttemptedOn = DateTime.Now;
                log.AttemptCount++;
                using MailMessage mail = new()
                {
                    From = new MailAddress(_options.Smtp.FromAddress, _options.Smtp.FromName),
                    Subject = subject,
                    Body = html,
                    IsBodyHtml = true,
                    BodyEncoding = Encoding.UTF8,
                    SubjectEncoding = Encoding.UTF8
                };
                mail.To.Add(address);
                using SmtpClient client = new(_options.Smtp.Host, _options.Smtp.Port)
                {
                    EnableSsl = _options.Smtp.UseSsl,
                    Credentials = new NetworkCredential(_options.Smtp.Username, _options.Smtp.Password)
                };
                await client.SendMailAsync(mail);
                log.DeliveryStatus = "Sent";
                log.SentOn = DateTime.Now;
                log.ErrorMessage = null;
            }
            catch (Exception ex)
            {
                log.DeliveryStatus = "Failed";
                log.ErrorMessage = ex.GetBaseException().Message[..Math.Min(ex.GetBaseException().Message.Length, 2000)];
                _logger.LogError(ex, "Unable to deliver notification email to {Recipient}: {Subject}", address, subject);
            }
            await _db.SaveChangesAsync();
        }
    }

    private static string H(string? value) => WebUtility.HtmlEncode(value ?? "-");
    private static string GetReminderType(string subject) =>
        subject.StartsWith("Overdue", StringComparison.OrdinalIgnoreCase) ? "Overdue Maintenance" :
        subject.StartsWith("Warranty", StringComparison.OrdinalIgnoreCase) ? "Warranty Expiration" : "PM Due Reminder";
}
