namespace LinkUp.Models.Domain
{
    public enum ReactionType
    {
        Like,
        Love,
        Haha,
        Wow,
        Sad,
        Angry
    }

    public class Reaction
    {
        public int Id { get; set; }
        public int PostId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public ReactionType Type { get; set; } = ReactionType.Like;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Post Post { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}