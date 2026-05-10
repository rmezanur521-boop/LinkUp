using LinkUp.Models.ViewModels;

namespace LinkUp.Services.Interfaces
{
    public interface IReactionService
    {
        Task<List<ReactionSummaryViewModel>> ReactAsync(int postId, string userId, string reactionType);
        Task<List<ReactionSummaryViewModel>> RemoveReactionAsync(int postId, string userId);
        Task<string?> GetUserReactionAsync(int postId, string userId);
    }
}