using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace LinkUp.Hubs
{
    [Authorize]
    public class CallHub : Hub
    {
        // userId -> connectionId
        private static readonly ConcurrentDictionary<string, string> OnlineUsers = new();

        // callId -> list of userIds in call
        private static readonly ConcurrentDictionary<string, List<string>> ActiveCalls = new();

        public override async Task OnConnectedAsync()
        {
            var userId = Context.UserIdentifier!;
            OnlineUsers[userId] = Context.ConnectionId;
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = Context.UserIdentifier!;
            OnlineUsers.TryRemove(userId, out _);

            // Remove from any active calls
            foreach (var call in ActiveCalls)
            {
                if (call.Value.Contains(userId))
                {
                    call.Value.Remove(userId);
                    // Notify others in call
                    foreach (var participantId in call.Value)
                    {
                        await Clients.User(participantId)
                            .SendAsync("ParticipantLeft", userId);
                    }
                    if (call.Value.Count == 0)
                        ActiveCalls.TryRemove(call.Key, out _);
                }
            }

            await base.OnDisconnectedAsync(exception);
        }

        // ── 1-on-1 Call Signaling ─────────────────────────────────

        public async Task InitiateCall(string receiverId, string callType, string callerName, string? callerAvatar)
        {
            var callerId = Context.UserIdentifier!;
            var callId = Guid.NewGuid().ToString();

            await Clients.User(receiverId).SendAsync("IncomingCall", new
            {
                callId,
                callerId,
                callerName,
                callerAvatar,
                callType  // "audio" or "video"
            });

            await Clients.User(callerId).SendAsync("CallInitiated", new
            {
                callId,
                receiverId
            });
        }

        public async Task AcceptCall(string callerId, string callId, string callType)
        {
            var receiverId = Context.UserIdentifier!;

            ActiveCalls[callId] = new List<string> { callerId, receiverId };

            await Clients.User(callerId).SendAsync("CallAccepted", new
            {
                callId,
                receiverId,
                callType
            });
        }

        public async Task RejectCall(string callerId, string callId)
        {
            var receiverId = Context.UserIdentifier!;
            await Clients.User(callerId).SendAsync("CallRejected", new
            {
                callId,
                receiverId
            });
        }

        public async Task EndCall(string otherUserId, string callId)
        {
            var userId = Context.UserIdentifier!;

            if (ActiveCalls.TryGetValue(callId, out var participants))
            {
                participants.Remove(userId);
                if (participants.Count == 0)
                    ActiveCalls.TryRemove(callId, out _);
            }

            await Clients.User(otherUserId).SendAsync("CallEnded", new { callId });
        }

        // ── WebRTC Signaling ──────────────────────────────────────

        public async Task SendOffer(string targetUserId, string callId, string sdp)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveOffer", new
            {
                callId,
                senderId,
                sdp
            });
        }

        public async Task SendAnswer(string targetUserId, string callId, string sdp)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveAnswer", new
            {
                callId,
                senderId,
                sdp
            });
        }

        public async Task SendIceCandidate(string targetUserId, string callId, string candidate)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveIceCandidate", new
            {
                callId,
                senderId,
                candidate
            });
        }

        // ── Group Call Signaling ──────────────────────────────────

        public async Task InitiateGroupCall(int groupId, string callType, string callerName, string? callerAvatar, List<string> memberIds)
        {
            var callerId = Context.UserIdentifier!;
            var callId = $"group_{groupId}_{Guid.NewGuid()}";

            ActiveCalls[callId] = new List<string> { callerId };

            foreach (var memberId in memberIds.Where(m => m != callerId))
            {
                await Clients.User(memberId).SendAsync("IncomingGroupCall", new
                {
                    callId,
                    groupId,
                    callerId,
                    callerName,
                    callerAvatar,
                    callType
                });
            }

            await Clients.User(callerId).SendAsync("GroupCallInitiated", new
            {
                callId,
                groupId,
                callType
            });
        }

        public async Task JoinGroupCall(string callId, string callType)
        {
            var userId = Context.UserIdentifier!;

            if (!ActiveCalls.ContainsKey(callId))
                ActiveCalls[callId] = new List<string>();

            var participants = ActiveCalls[callId];

            // Notify existing participants about new joiner
            foreach (var participantId in participants)
            {
                await Clients.User(participantId).SendAsync("ParticipantJoined", new
                {
                    userId,
                    callId
                });
            }

            // Send existing participants list to new joiner
            await Clients.User(userId).SendAsync("ExistingParticipants", new
            {
                callId,
                participants = participants.ToList()
            });

            participants.Add(userId);
        }

        public async Task LeaveGroupCall(string callId)
        {
            var userId = Context.UserIdentifier!;

            if (ActiveCalls.TryGetValue(callId, out var participants))
            {
                participants.Remove(userId);

                foreach (var participantId in participants)
                {
                    await Clients.User(participantId).SendAsync("ParticipantLeft", userId);
                }

                if (participants.Count == 0)
                    ActiveCalls.TryRemove(callId, out _);
            }
        }

        public async Task SendGroupOffer(string targetUserId, string callId, string sdp)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveGroupOffer", new
            {
                callId,
                senderId,
                sdp
            });
        }

        public async Task SendGroupAnswer(string targetUserId, string callId, string sdp)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveGroupAnswer", new
            {
                callId,
                senderId,
                sdp
            });
        }

        public async Task SendGroupIceCandidate(string targetUserId, string callId, string candidate)
        {
            var senderId = Context.UserIdentifier!;
            await Clients.User(targetUserId).SendAsync("ReceiveGroupIceCandidate", new
            {
                callId,
                senderId,
                candidate
            });
        }

        // ── Toggle Media ──────────────────────────────────────────

        public async Task ToggleMute(string callId, bool isMuted)
        {
            var userId = Context.UserIdentifier!;
            if (ActiveCalls.TryGetValue(callId, out var participants))
            {
                foreach (var p in participants.Where(p => p != userId))
                {
                    await Clients.User(p).SendAsync("ParticipantMuted", new
                    {
                        userId,
                        isMuted
                    });
                }
            }
        }

        public async Task ToggleVideo(string callId, bool isVideoOff)
        {
            var userId = Context.UserIdentifier!;
            if (ActiveCalls.TryGetValue(callId, out var participants))
            {
                foreach (var p in participants.Where(p => p != userId))
                {
                    await Clients.User(p).SendAsync("ParticipantVideoToggled", new
                    {
                        userId,
                        isVideoOff
                    });
                }
            }
        }
    }
}