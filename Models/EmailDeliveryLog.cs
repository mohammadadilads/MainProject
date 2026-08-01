using System.ComponentModel.DataAnnotations;

namespace IncidentRegistrationMvc.Models;

public class EmailDeliveryLog : IClientEntity
{
    public long Id { get; set; }
    public int ClientId { get; set; }

    [Required, StringLength(100)]
    public string NotificationType { get; set; } = string.Empty;

    [Required, StringLength(320)]
    public string FromAddress { get; set; } = string.Empty;

    [Required, StringLength(320)]
    public string ToAddress { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    public string Body { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string DeliveryStatus { get; set; } = "Pending";

    public int? FormResponseId { get; set; }
    public FormResponse? FormResponse { get; set; }
    public int? LocationMachineMasterId { get; set; }
    public LocationMachineMaster? LocationMachineMaster { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.Now;
    public DateTime? AttemptedOn { get; set; }
    public DateTime? SentOn { get; set; }
    public int AttemptCount { get; set; }

    [StringLength(2000)]
    public string? ErrorMessage { get; set; }
}
