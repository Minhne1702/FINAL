using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINAL.Models
{
    public class ChatMessage
    {
        public int Id { get; set; }

        public string SenderId { get; set; }
        public string? ReceiverId { get; set; }

        public string Message { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public bool IsRead { get; set; } = false;

        [ForeignKey("SenderId")]
        public virtual ApplicationUser Sender { get; set; }
    }
}