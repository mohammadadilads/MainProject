using System.ComponentModel.DataAnnotations;

namespace IncidentRegistrationMvc.Models;

public class ApprovedEmailDomain : IClientEntity
{
    public int Id { get; set; }
    public int ClientId { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Approved domain")]
    public string Domain { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedOn { get; set; } = DateTime.Now;
}
