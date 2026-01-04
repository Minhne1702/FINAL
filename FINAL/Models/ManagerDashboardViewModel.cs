using System.Collections.Generic;

namespace FINAL.Models
{
    public class ManagerDashboardViewModel
    {
        public List<LocationStatus> IndoorLocations { get; set; } = new List<LocationStatus>();
        public List<LocationStatus> OutdoorLocations { get; set; } = new List<LocationStatus>();
        public List<Event> MyEvents { get; set; } = new List<Event>();
    }

    public class LocationStatus
    {
        public string Name { get; set; }
        public bool IsBusy { get; set; }
        public string CurrentEvent { get; set; }
        public string EndTime { get; set; }
    }
}