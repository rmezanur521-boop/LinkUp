using LinkUp.Data;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Services
{
    public class NotificationService : INotificationService
    {
        private readonly AppDbContext _db;

        public NotificationService(AppDbContext db)
        {
            _db = db;
        }

        public async Task CreateAsync(
            string recipientId, string senderId, string type,
            string message, string? link = null, int? postId = null)
        {
            if (recipientId == senderId) return;

            if (!Enum.TryParse<NotificationType>(type, out var notifType))
                return;

            var notification = new Notification
            {
                RecipientId = recipientId,
                SenderId = senderId,
                Type = notifType,
                Message = message,
                Link = link,
                PostId = postId,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };

            _db.Notifications.Add(notification);
            await _db.SaveChangesAsync();
        }

        public async Task<List<NotificationViewModel>> GetNotificationsAsync(string userId, int count = 10)
        {
            return await _db.Notifications
                .Where(n => n.RecipientId == userId)
                .Include(n => n.Sender)
                .OrderByDescending(n => n.CreatedAt)
                .Take(count)
                .Select(n => new NotificationViewModel
                {
                    Id = n.Id,
                    SenderId = n.SenderId,
                    SenderName = $"{n.Sender.FirstName} {n.Sender.LastName}",
                    SenderProfilePicture = n.Sender.ProfilePicture,
                    Type = n.Type.ToString(),
                    Emoji = GetEmoji(n.Type),
                    Message = n.Message,
                    Link = n.Link,
                    IsRead = n.IsRead,
                    CreatedAt = n.CreatedAt,
                    PostId = n.PostId
                })
                .ToListAsync();
        }

        public async Task<int> GetUnreadCountAsync(string userId)
        {
            return await _db.Notifications
                .CountAsync(n => n.RecipientId == userId && !n.IsRead);
        }

        public async Task MarkAsReadAsync(int notificationId, string userId)
        {
            var notif = await _db.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.RecipientId == userId);

            if (notif != null)
            {
                notif.IsRead = true;
                await _db.SaveChangesAsync();
            }
        }

        public async Task MarkAllAsReadAsync(string userId)
        {
            var unread = await _db.Notifications
                .Where(n => n.RecipientId == userId && !n.IsRead)
                .ToListAsync();

            unread.ForEach(n => n.IsRead = true);
            await _db.SaveChangesAsync();
        }

        private static string GetEmoji(NotificationType type) => type switch
        {
            NotificationType.FriendRequest => "👤",
            NotificationType.Reaction => "👍",
            NotificationType.Comment => "💬",
            NotificationType.Reply => "↩️",
            NotificationType.Share => "🔁",
            _ => "🔔"
        };
    }
}