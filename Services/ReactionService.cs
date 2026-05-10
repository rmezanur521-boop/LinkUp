using LinkUp.Data;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Services
{
    public class ReactionService : IReactionService
    {
        private readonly AppDbContext _db;

        public ReactionService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<ReactionSummaryViewModel>> ReactAsync(int postId, string userId, string reactionType)
        {
            if (!Enum.TryParse<ReactionType>(reactionType, out var type))
                type = ReactionType.Like;

            var existing = await _db.Reactions
                .FirstOrDefaultAsync(r => r.PostId == postId && r.UserId == userId);

            if (existing != null)
            {
                existing.Type = type;
                existing.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                _db.Reactions.Add(new Reaction
                {
                    PostId = postId,
                    UserId = userId,
                    Type = type,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync();
            return await GetSummaryAsync(postId);
        }

        public async Task<List<ReactionSummaryViewModel>> RemoveReactionAsync(int postId, string userId)
        {
            var reaction = await _db.Reactions
                .FirstOrDefaultAsync(r => r.PostId == postId && r.UserId == userId);

            if (reaction != null)
            {
                _db.Reactions.Remove(reaction);
                await _db.SaveChangesAsync();
            }

            return await GetSummaryAsync(postId);
        }

        public async Task<string?> GetUserReactionAsync(int postId, string userId)
        {
            var reaction = await _db.Reactions
                .FirstOrDefaultAsync(r => r.PostId == postId && r.UserId == userId);

            return reaction?.Type.ToString();
        }

        private async Task<List<ReactionSummaryViewModel>> GetSummaryAsync(int postId)
        {
            var emojis = new Dictionary<string, string>
            {
                { "Like", "👍" }, { "Love", "❤️" }, { "Haha", "😂" },
                { "Wow", "😮" }, { "Sad", "😢" }, { "Angry", "😡" }
            };

            return await _db.Reactions
                .Where(r => r.PostId == postId)
                .GroupBy(r => r.Type)
                .Select(g => new ReactionSummaryViewModel
                {
                    Type = g.Key.ToString(),
                    Emoji = emojis.GetValueOrDefault(g.Key.ToString(), "👍"),
                    Count = g.Count()
                })
                .OrderByDescending(r => r.Count)
                .ToListAsync();
        }
    }
}