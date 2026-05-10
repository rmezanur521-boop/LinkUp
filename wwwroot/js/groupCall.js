// ── SignalR Connection ────────────────────────────────────────

const connection = new signalR.HubConnectionBuilder()
    .withUrl("/callHub")
    .withAutomaticReconnect()
    .build();

// ── State ─────────────────────────────────────────────────────

let localStream = null;
let peerConnections = {};   // userId -> RTCPeerConnection
let currentCallId = null;
let currentCallType = 'video';
let isMuted = false;
let isVideoOff = false;
let callTimerInterval = null;
let callSeconds = 0;
let isInCall = false;
let incomingCallData = null;
let participants = [];

const iceConfig = {
    iceServers: [
        { urls: 'stun:stun.l.google.com:19302' },
        { urls: 'stun:stun1.l.google.com:19302' }
    ]
};

// ── Start SignalR ─────────────────────────────────────────────

connection.start().then(() => {
    console.log('Group CallHub connected');
}).catch(err => console.error('Group CallHub error:', err));

// ── SignalR Events ────────────────────────────────────────────

connection.on("IncomingGroupCall", function (data) {
    incomingCallData = data;
    document.getElementById('incomingCallerName').textContent = data.callerName;
    document.getElementById('incomingCallTypeBadge').textContent =
        data.callType === 'video' ? '📹 Incoming group video call' : '📞 Incoming group audio call';
    document.getElementById('incomingOverlay').style.display = 'flex';
    document.getElementById('preCallArea').style.display = 'none';
});

connection.on("GroupCallInitiated", function (data) {
    currentCallId = data.callId;
    currentCallType = data.callType;
});

connection.on("ExistingParticipants", async function (data) {
    currentCallId = data.callId;
    participants = data.participants;

    for (const participantId of data.participants) {
        await createPeerConnectionForUser(participantId, true);
    }
});

connection.on("ParticipantJoined", async function (data) {
    if (!participants.includes(data.userId)) {
        participants.push(data.userId);
        updateParticipantCount();
        await createPeerConnectionForUser(data.userId, false);
    }
});

connection.on("ParticipantLeft", function (userId) {
    participants = participants.filter(p => p !== userId);
    updateParticipantCount();
    removePeerConnection(userId);
    removeParticipantTile(userId);
});

connection.on("ReceiveGroupOffer", async function (data) {
    const { callId, senderId, sdp } = data;
    currentCallId = callId;

    if (!peerConnections[senderId]) {
        await createPeerConnectionForUser(senderId, false);
    }

    const pc = peerConnections[senderId];
    await pc.setRemoteDescription(new RTCSessionDescription({ type: 'offer', sdp }));
    const answer = await pc.createAnswer();
    await pc.setLocalDescription(answer);
    await connection.invoke("SendGroupAnswer", senderId, callId, answer.sdp);
});

connection.on("ReceiveGroupAnswer", async function (data) {
    const pc = peerConnections[data.senderId];
    if (pc) {
        await pc.setRemoteDescription(
            new RTCSessionDescription({ type: 'answer', sdp: data.sdp }));
    }
});

connection.on("ReceiveGroupIceCandidate", async function (data) {
    const pc = peerConnections[data.senderId];
    if (pc && data.candidate) {
        try {
            await pc.addIceCandidate(new RTCIceCandidate(JSON.parse(data.candidate)));
        } catch (e) {
            console.error('ICE error:', e);
        }
    }
});

connection.on("ParticipantMuted", function (data) {
    const tile = document.getElementById(`tile_${data.userId}`);
    if (tile) {
        const muteIcon = tile.querySelector('.participant-mute-icon');
        if (muteIcon) muteIcon.style.display = data.isMuted ? 'inline' : 'none';
    }
});

connection.on("ParticipantVideoToggled", function (data) {
    const tile = document.getElementById(`tile_${data.userId}`);
    if (tile) {
        const video = tile.querySelector('.participant-video');
        const videoOff = tile.querySelector('.participant-video-off');
        if (video) video.style.display = data.isVideoOff ? 'none' : 'block';
        if (videoOff) videoOff.style.display = data.isVideoOff ? 'flex' : 'none';
    }
});

// ── Call Actions ──────────────────────────────────────────────

async function startGroupCall(callType) {
    currentCallType = callType;
    document.getElementById('preCallArea').style.display = 'none';

    try {
        localStream = await getMediaStream(callType);
        attachLocalStream();
    } catch (e) {
        alert('Could not access camera/microphone: ' + e.message);
        showPreCall();
        return;
    }

    await connection.invoke("InitiateGroupCall",
        groupId, callType, currentUserName,
        currentUserAvatar, memberIds);

    showCallUI(callType);
    await connection.invoke("JoinGroupCall", currentCallId || `group_${groupId}_${Date.now()}`, callType);
}

async function joinGroupCall() {
    const data = incomingCallData;
    if (!data) return;

    currentCallId = data.callId;
    currentCallType = data.callType;
    document.getElementById('incomingOverlay').style.display = 'none';

    try {
        localStream = await getMediaStream(data.callType);
        attachLocalStream();
    } catch (e) {
        alert('Could not access camera/microphone');
        return;
    }

    showCallUI(data.callType);
    await connection.invoke("JoinGroupCall", data.callId, data.callType);
}

function declineGroupCall() {
    document.getElementById('incomingOverlay').style.display = 'none';
    incomingCallData = null;
    showPreCall();
}

function leaveGroupCall() {
    if (currentCallId) {
        connection.invoke("LeaveGroupCall", currentCallId);
    }
    stopCallTimer();
    cleanupAllPeerConnections();
    cleanupMedia();
    isInCall = false;
    showPreCall();
}

function showCallUI(callType) {
    isInCall = true;
    document.getElementById('preCallArea').style.display = 'none';
    document.getElementById('callControls').style.display = 'flex';
    startCallTimer();
    updateParticipantCount();

    if (callType === 'audio') {
        document.getElementById('btnVideo').style.display = 'none';
        const localTile = document.getElementById('tile_local');
        if (localTile) {
            const video = localTile.querySelector('.participant-video');
            const videoOff = localTile.querySelector('.participant-video-off');
            if (video) video.style.display = 'none';
            if (videoOff) videoOff.style.display = 'flex';
        }
    }
}

function showPreCall() {
    document.getElementById('preCallArea').style.display = 'flex';
    document.getElementById('callControls').style.display = 'none';
}

// ── WebRTC Per-User ───────────────────────────────────────────

async function createPeerConnectionForUser(userId, isInitiator) {
    if (peerConnections[userId]) return;

    const pc = new RTCPeerConnection(iceConfig);
    peerConnections[userId] = pc;

    if (localStream) {
        localStream.getTracks().forEach(track => pc.addTrack(track, localStream));
    }

    pc.onicecandidate = async (event) => {
        if (event.candidate) {
            await connection.invoke("SendGroupIceCandidate",
                userId, currentCallId, JSON.stringify(event.candidate));
        }
    };

    pc.ontrack = (event) => {
        addOrUpdateParticipantTile(userId, event.streams[0]);
    };

    pc.oniceconnectionstatechange = () => {
        if (pc.iceConnectionState === 'disconnected') {
            removePeerConnection(userId);
            removeParticipantTile(userId);
        }
    };

    if (isInitiator) {
        const offer = await pc.createOffer();
        await pc.setLocalDescription(offer);
        await connection.invoke("SendGroupOffer", userId, currentCallId, offer.sdp);
    }

    return pc;
}

function addOrUpdateParticipantTile(userId, stream) {
    let tile = document.getElementById(`tile_${userId}`);
    const name = memberNames[userId] || 'Unknown';
    const avatar = memberAvatars[userId] || '';
    const initial = name[0] || 'U';

    if (!tile) {
        tile = document.createElement('div');
        tile.className = 'participant-tile';
        tile.id = `tile_${userId}`;

        tile.innerHTML = `
            <video class="participant-video" autoplay playsinline
                   id="video_${userId}"></video>
            <div class="participant-video-off" id="videoOff_${userId}" style="display:none">
                ${avatar
                ? `<img src="/uploads/profile-pictures/${avatar}"
                            class="participant-avatar-img" alt="${name}" />`
                : `<div class="avatar-initials lg">${initial}</div>`
            }
            </div>
            <div class="participant-info">
                <span class="participant-name">${escapeHtml(name)}</span>
                <span class="participant-mute-icon" style="display:none">🔇</span>
            </div>`;

        document.getElementById('participantsGrid').appendChild(tile);
        updateParticipantCount();
    }

    const videoEl = document.getElementById(`video_${userId}`);
    if (videoEl) {
        videoEl.srcObject = stream;
        videoEl.style.display = 'block';
        const off = document.getElementById(`videoOff_${userId}`);
        if (off) off.style.display = 'none';
    }
}

function removeParticipantTile(userId) {
    const tile = document.getElementById(`tile_${userId}`);
    if (tile) tile.remove();
    updateParticipantCount();
}

function removePeerConnection(userId) {
    const pc = peerConnections[userId];
    if (pc) {
        pc.close();
        delete peerConnections[userId];
    }
    participants = participants.filter(p => p !== userId);
}

function cleanupAllPeerConnections() {
    Object.values(peerConnections).forEach(pc => pc.close());
    peerConnections = {};
    participants = [];
}

function updateParticipantCount() {
    const total = Object.keys(peerConnections).length + 1;
    const el = document.getElementById('participantCount');
    if (el) el.textContent = `${total} participant${total !== 1 ? 's' : ''}`;
}

// ── Media Controls ────────────────────────────────────────────

function toggleMute() {
    if (!localStream) return;
    isMuted = !isMuted;
    localStream.getAudioTracks().forEach(t => t.enabled = !isMuted);
    document.getElementById('muteIcon').textContent = isMuted ? '🔇' : '🎤';
    document.getElementById('btnMute').classList.toggle('active', isMuted);
    document.getElementById('localMuteIcon').style.display = isMuted ? 'inline' : 'none';
    if (currentCallId) {
        connection.invoke("ToggleMute", currentCallId, isMuted);
    }
}

function toggleVideo() {
    if (!localStream) return;
    isVideoOff = !isVideoOff;
    localStream.getVideoTracks().forEach(t => t.enabled = !isVideoOff);
    document.getElementById('videoIcon').textContent = isVideoOff ? '📷' : '📹';
    document.getElementById('btnVideo').classList.toggle('active', isVideoOff);

    const localTile = document.getElementById('tile_local');
    if (localTile) {
        const video = localTile.querySelector('.participant-video');
        const videoOff = localTile.querySelector('.participant-video-off');
        if (video) video.style.display = isVideoOff ? 'none' : 'block';
        if (videoOff) videoOff.style.display = isVideoOff ? 'flex' : 'none';
    }

    if (currentCallId) {
        connection.invoke("ToggleVideo", currentCallId, isVideoOff);
    }
}

function toggleSpeaker() {
    isSpeakerOff = !isSpeakerOff;
    document.querySelectorAll('.participant-video').forEach(v => {
        if (v.id !== 'localVideo') v.muted = isSpeakerOff;
    });
    document.getElementById('btnSpeaker').classList.toggle('active', isSpeakerOff);
}

// ── Helpers ───────────────────────────────────────────────────

async function getMediaStream(callType) {
    if (callType === 'audio') {
        return await navigator.mediaDevices.getUserMedia({ audio: true, video: false });
    }
    return await navigator.mediaDevices.getUserMedia({ audio: true, video: true });
}

function attachLocalStream() {
    const localVideo = document.getElementById('localVideo');
    if (localVideo && localStream) {
        localVideo.srcObject = localStream;
    }
}

function cleanupMedia() {
    if (localStream) {
        localStream.getTracks().forEach(t => t.stop());
        localStream = null;
    }
}

function startCallTimer() {
    callSeconds = 0;
    callTimerInterval = setInterval(() => {
        callSeconds++;
        const m = String(Math.floor(callSeconds / 60)).padStart(2, '0');
        const s = String(callSeconds % 60).padStart(2, '0');
        const el = document.getElementById('callTimer');
        if (el) el.textContent = `${m}:${s}`;
    }, 1000);
}

function stopCallTimer() {
    if (callTimerInterval) {
        clearInterval(callTimerInterval);
        callTimerInterval = null;
    }
}

function escapeHtml(text) {
    const d = document.createElement('div');
    d.appendChild(document.createTextNode(String(text)));
    return d.innerHTML;
}

window.addEventListener('beforeunload', () => {
    if (isInCall && currentCallId) {
        connection.invoke("LeaveGroupCall", currentCallId);
    }
    cleanupMedia();
    cleanupAllPeerConnections();
});