namespace LinkUp.Models.ViewModels
{
    public class PostViewModel
    {
        public int Id { get; set; }
        public string AuthorId { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public string? AuthorProfilePicture { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? ImagePath { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsEdited { get; set; }
        public bool IsOwnPost { get; set; }
        public bool IsShared { get; set; }
        public int? SharedFromPostId { get; set; }
        public PostViewModel? SharedFromPost { get; set; }
        public int ShareCount { get; set; }
        public int TotalComments { get; set; }
        public List<ReactionSummaryViewModel> ReactionSummary { get; set; } = new();
        public int TotalReactions { get; set; }
        public string? CurrentUserReaction { get; set; }
        public List<CommentViewModel> Comments { get; set; } = new();
        public FriendStatusOnPost FriendStatus { get; set; }
    }

    public enum FriendStatusOnPost
    {
        Self,
        Friend,
        RequestSent,
        RequestReceived,
        None
    }

    public class ReactionSummaryViewModel
    {
        public string Type { get; set; } = string.Empty;
        public string Emoji { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class CreatePostViewModel
    {
        public string Content { get; set; } = string.Empty;
        public IFormFile? ImageFile { get; set; }
    }

    public class EditPostViewModel
    {
        public int Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? ExistingImagePath { get; set; }
        public IFormFile? ImageFile { get; set; }
        public bool RemoveImage { get; set; }
    }

    public class FeedViewModel
    {
        public List<PostViewModel> Posts { get; set; } = new();
        public CreatePostViewModel NewPost { get; set; } = new();
    }
}