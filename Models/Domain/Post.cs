namespace LinkUp.Models.Domain
{
    public class Post
    {
        public int Id { get; set; }
        public string AuthorId { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? ImagePath { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public bool IsEdited { get; set; } = false;
        public int? SharedFromPostId { get; set; }

        public AppUser Author { get; set; } = null!;
        public Post? SharedFromPost { get; set; }
        public ICollection<Post> Shares { get; set; } = new List<Post>();
        public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();
        public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    }
}