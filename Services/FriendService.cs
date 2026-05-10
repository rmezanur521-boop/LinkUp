using LinkUp.Data;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Services
{
    public class FriendService : IFriendService
    {
        private readonly AppDbContext _db;

        public FriendService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<FriendViewModel>> GetFriendsAsync(string userId)
        {
            var friendships = await _db.Friendships
                .Where(f => f.UserId == userId || f.FriendId == userId)
                .Include(f => f.User)
                .Include(f => f.Friend)
                .ToListAsync();

            return friendships.Select(f =>
            {
                var friend = f.UserId == userId ? f.Friend : f.User;
                return new FriendViewModel
                {
                    Id = friend.Id,
                    FullName = $"{friend.FirstName} {friend.LastName}",
                    ProfilePicture = friend.ProfilePicture,
                    Bio = friend.Bio
                };
            }).ToList();
        }

        public async Task<List<FriendRequestViewModel>> GetPendingRequestsAsync(string userId)
        {
            return await _db.FriendRequests
                .Where(r => r.ReceiverId == userId && r.Status == FriendRequestStatus.Pending)
                .Include(r => r.Sender)
                .Select(r => new FriendRequestViewModel
                {
                    Id = r.Id,
                    SenderId = r.SenderId,
                    SenderName = $"{r.Sender.FirstName} {r.Sender.LastName}",
                    SenderProfilePicture = r.Sender.ProfilePicture,
                    SentAt = r.SentAt
                })
                .ToListAsync();
        }

        public async Task<List<FriendViewModel>> SearchUsersAsync(string query, string currentUserId)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<FriendViewModel>();

            query = query.ToLower();

            return await _db.Users
                .Where(u => u.Id != currentUserId &&
                    (
                        u.FirstName.ToLower().Contains(query) ||
                        u.LastName.ToLower().Contains(query) ||
                        u.Email!.ToLower().Contains(query)
                    ))
                .Select(u => new FriendViewModel
                {
                    Id = u.Id,
                    FullName = $"{u.FirstName} {u.LastName}",
                    ProfilePicture = u.ProfilePicture,
                    Bio = u.Bio,

                    // ✅ Already friend
                    IsFriend = _db.Friendships.Any(f =>
                        (f.UserId == currentUserId && f.FriendId == u.Id) ||
                        (f.UserId == u.Id && f.FriendId == currentUserId)
                    ),

                    // ✅ Request sent
                    IsRequestSent = _db.FriendRequests.Any(r =>
                        r.SenderId == currentUserId &&
                        r.ReceiverId == u.Id &&
                        r.Status == FriendRequestStatus.Pending
                    )
                })
                .Take(20)
                .ToListAsync();
        }

        public async Task<bool> SendFriendRequestAsync(string senderId, string receiverId)
        {
            var exists = await _db.FriendRequests.AnyAsync(r =>
                ((r.SenderId == senderId && r.ReceiverId == receiverId) ||
                 (r.SenderId == receiverId && r.ReceiverId == senderId)) &&
                r.Status == FriendRequestStatus.Pending);

            if (exists) return false;

            var alreadyFriends = await AreFriendsAsync(senderId, receiverId);
            if (alreadyFriends) return false;

            _db.FriendRequests.Add(new FriendRequest
            {
                SenderId = senderId,
                ReceiverId = receiverId,
                Status = FriendRequestStatus.Pending,
                SentAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> AcceptFriendRequestAsync(int requestId, string currentUserId)
        {
            var request = await _db.FriendRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.ReceiverId == currentUserId);

            if (request == null) return false;

            request.Status = FriendRequestStatus.Accepted;

            _db.Friendships.Add(new Friendship
            {
                UserId = request.SenderId,
                FriendId = request.ReceiverId,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RejectFriendRequestAsync(int requestId, string currentUserId)
        {
            var request = await _db.FriendRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.ReceiverId == currentUserId);

            if (request == null) return false;

            request.Status = FriendRequestStatus.Rejected;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> AreFriendsAsync(string userId1, string userId2)
        {
            return await _db.Friendships.AnyAsync(f =>
                (f.UserId == userId1 && f.FriendId == userId2) ||
                (f.UserId == userId2 && f.FriendId == userId1)
                );
        }

        public async Task<bool> UnfriendAsync(string userId, string friendId)
        {
            var friendship = await _db.Friendships.FirstOrDefaultAsync(f =>
                (f.UserId == userId && f.FriendId == friendId) ||
                (f.UserId == friendId && f.FriendId == userId));

            if (friendship == null) return false;

            _db.Friendships.Remove(friendship);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<FriendStatusOnPost> GetFriendStatusAsync(string currentUserId, string targetUserId)
        {
            if (currentUserId == targetUserId) return FriendStatusOnPost.Self;

            bool isFriend = await AreFriendsAsync(currentUserId, targetUserId);
            if (isFriend) return FriendStatusOnPost.Friend;

            bool sent = await _db.FriendRequests.AnyAsync(r =>
                r.SenderId == currentUserId &&
                r.ReceiverId == targetUserId &&
                r.Status == FriendRequestStatus.Pending);

            if (sent) return FriendStatusOnPost.RequestSent;

            bool received = await _db.FriendRequests.AnyAsync(r =>
                r.SenderId == targetUserId &&
                r.ReceiverId == currentUserId &&
                r.Status == FriendRequestStatus.Pending);

            if (received) return FriendStatusOnPost.RequestReceived;

            return FriendStatusOnPost.None;
        }

        public async Task<int> GetFriendRequestIdAsync(string senderId, string receiverId)
        {
            var req = await _db.FriendRequests.FirstOrDefaultAsync(r =>
                r.SenderId == senderId &&
                r.ReceiverId == receiverId &&
                r.Status == FriendRequestStatus.Pending);

            return req?.Id ?? 0;
        }
    }
}