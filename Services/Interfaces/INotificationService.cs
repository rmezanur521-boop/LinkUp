using LinkUp.Models.ViewModels;

namespace LinkUp.Services.Interfaces
{
    public interface INotificationService
    {
        Task CreateAsync(string recipientId, string senderId, string type, string message, string? link = null, int? postId = null);
        Task<List<NotificationViewModel>> GetNotificationsAsync(string userId, int count = 10);
        Task<int> GetUnreadCountAsync(string userId);
        Task MarkAsReadAsync(int notificationId, string userId);
        Task MarkAllAsReadAsync(string userId);
    }
}