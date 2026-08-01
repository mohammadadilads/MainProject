using IncidentRegistrationMvc.Models;

namespace IncidentRegistrationMvc.Services;

public interface INotificationSender
{
    Task SendNewReportAsync(FormResponse report, IEnumerable<string> recipients, string reportUrl);
    Task SendReportStatusChangedAsync(FormResponse report, string oldStatus, IEnumerable<string> recipients, string reportUrl);
    Task SendMaintenanceReminderAsync(LocationMachineMaster machine, IEnumerable<string> recipients, string subject, string message);
}
