namespace FINAL.Models
{
    public class EventTask
    {
        public int Id { get; set; }
        public string Time { get; set; }
        public string Description { get; set; }
        public int EventId { get; set; }
        public virtual Event Event { get; set; }
    }
}