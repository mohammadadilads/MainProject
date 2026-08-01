namespace IncidentRegistrationMvc.Models;

public class DashboardViewModel
{
    public List<FormResponse> Reports { get; set; } = [];
    public int TotalMachines { get; set; }
    public int NewMachines { get; set; }
    public int OldMachines { get; set; }
    public int ActiveMachines { get; set; }
    public int UnderMaintenanceMachines { get; set; }
    public int EndOfLifeMachines { get; set; }
    public int OpenReports { get; set; }
    public int CompletedReports { get; set; }
}
