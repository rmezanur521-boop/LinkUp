using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;

namespace LinkUp.Services.Interfaces
{
    public interface IPostService
    {
        Task<List<PostViewModel>> GetFeedAsync(string currentUserId);
        Task<List<PostViewModel>> GetUserPostsAsync(string userId, string currentUserId);
        Task<PostViewModel?> GetPostByIdAsync(int postId, string currentUserId);
        Task<Post> CreatePostAsync(string authorId, string content, IFormFile? imageFile);
        Task<bool> EditPostAsync(int postId, string userId, string content, IFormFile? imageFile, bool removeImage);
        Task<bool> DeletePostAsync(int postId, string userId);
        Task<bool> SharePostAsync(int postId, string userId);
    }
}