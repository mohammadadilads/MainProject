using IncidentRegistrationMvc.Data;
using IncidentRegistrationMvc.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IncidentRegistrationMvc.Services;

public sealed class MaintenanceReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MaintenanceReminderService> _logger;

    public MaintenanceReminderService(IServiceScopeFactory scopeFactory, ILogger<MaintenanceReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessAsync(stoppingToken); }
            catch (Exception ex) { _logger.LogError(ex, "Maintenance reminder processing failed."); }
            await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
        }
    }

    private async Task ProcessAsync(CancellationToken token)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        INotificationSender sender = scope.ServiceProvider.GetRequiredService<INotificationSender>();
        NotificationOptions options = scope.ServiceProvider.GetRequiredService<IOptions<NotificationOptions>>().Value;
        DateTime today = DateTime.Today;

        List<LocationMachineMaster> machines = await db.LocationMachineMasters
            .Where(x => x.IsActive && !LocationMachineMaster.EndOfLifeStatuses.Contains(x.LifecycleStatus) &&
                ((x.AnnualPreventiveDueDate.HasValue && x.AnnualPreventiveDueDate <= today.AddDays(options.PreventiveMaintenanceReminderDays)) ||
                 (x.WarrantyExpirationDate.HasValue && x.WarrantyExpirationDate >= today &&
                  x.WarrantyExpirationDate <= today.AddDays(options.WarrantyReminderDays))))
            .ToListAsync(token);

        foreach (LocationMachineMaster machine in machines)
        {
            List<User> admins = await db.Users.Include(x => x.AccessRights)
                .Where(x => x.ClientId == machine.ClientId && x.IsActive &&
                    (x.UserType == SystemRoles.SystemOwner || x.UserType == SystemRoles.SuperAdmin || (x.UserType == SystemRoles.Admin &&
                     x.AccessRights.Any(a => a.UserAccessRightId == machine.UserAccessRightId))))
                .ToListAsync(token);

            string subject;
            string message;
            if (machine.AnnualPreventiveDueDate?.Date < today)
            {
                subject = $"Overdue maintenance: {machine.EchoMachine}";
                message = $"Preventive maintenance was due {machine.AnnualPreventiveDueDate:dd MMM yyyy}.";
            }
            else if (machine.AnnualPreventiveDueDate.HasValue)
            {
                subject = $"PM due reminder: {machine.EchoMachine}";
                message = $"Preventive maintenance is due {machine.AnnualPreventiveDueDate:dd MMM yyyy}.";
            }
            else
            {
                subject = $"Warranty expiration: {machine.EchoMachine}";
                message = $"Warranty expires {machine.WarrantyExpirationDate:dd MMM yyyy}.";
            }

            foreach (User admin in admins)
            {
                bool sentToday = await db.UserNotifications.AnyAsync(x => x.UserId == admin.UserId &&
                    x.Title == subject && x.CreatedOn >= today, token);
                if (!sentToday)
                    db.UserNotifications.Add(new UserNotification
                    {
                        ClientId = machine.ClientId,
                        UserId = admin.UserId,
                        Title = subject,
                        Message = message,
                        Url = "/LocationMachineMasters"
                    });
            }
            await db.SaveChangesAsync(token);
            await sender.SendMaintenanceReminderAsync(machine, admins.Select(x => x.Email), subject, message);
        }
    }
}
