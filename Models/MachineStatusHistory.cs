using System.ComponentModel.DataAnnotations;

namespace IncidentRegistrationMvc.Models;

public class MachineStatusHistory : IClientEntity
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int LocationMachineMasterId { get; set; }
    public LocationMachineMaster? LocationMachineMaster { get; set; }

    [Required, StringLength(50)]
    public string OldStatus { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string NewStatus { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }

    public int? ChangedByUserId { get; set; }
    public User? ChangedByUser { get; set; }
    public DateTime ChangedOn { get; set; } = DateTime.Now;
}
