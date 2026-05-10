namespace LinkUp.Models.Domain
{
    public enum NotificationType
    {
        FriendRequest,
        Reaction,
        Comment,
        Reply,
        Share
    }

    public class Notification
    {
        public int Id { get; set; }
        public string RecipientId { get; set; } = string.Empty;
        public string SenderId { get; set; } = string.Empty;
        public NotificationType Type { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Link { get; set; }
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public int? PostId { get; set; }

        public AppUser Recipient { get; set; } = null!;
        public AppUser Sender { get; set; } = null!;
        public Post? Post { get; set; }
    }
}