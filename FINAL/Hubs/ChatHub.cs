using Microsoft.AspNetCore.SignalR;

namespace FINAL.Hubs
{
    public class ChatHub : Hub
    {
        public async Task SendMessage(string user, string message, string receiverId, string senderId)
        {
            if (!string.IsNullOrEmpty(receiverId))
            {
                await Clients.User(receiverId).SendAsync("ReceiveMessage", user, message, senderId);
            }
            else
            {
                await Clients.All.SendAsync("ReceiveMessage", user, message, senderId);
            }
        }
    }
}