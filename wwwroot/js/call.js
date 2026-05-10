// ── SignalR Connection ────────────────────────────────────────

const connection = new signalR.HubConnectionBuilder()
    .withUrl("/callHub")
    .withAutomaticReconnect()
    .build();

// ── State ─────────────────────────────────────────────────────

let localStream = null;
let remoteStream = null;
let peerConnection = null;
let currentCallId = null;
let currentCallType = 'video';
let isMuted = false;
let isVideoOff = false;
let isSpeakerOff = false;
let callTimerInterval = null;
let callSeconds = 0;
let isInCall = false;
let incomingCallData = null;

const iceConfig = {
    iceServers: [
        { urls: 'stun:stun.l.google.com:19302' },
        { urls: 'stun:stun1.l.google.com:19302' }
    ]
};

// ── Start SignalR ─────────────────────────────────────────────

connection.start().then(() => {
    console.log('CallHub connected');
    // If navigated to this page with callType set, auto-show pre-call
    if (initialCallType) {
        showPreCall();
    }
}).catch(err => console.error('CallHub error:', err));

// ── SignalR Incoming Events ───────────────────────────────────

connection.on("IncomingCall", function (data) {
    incomingCallData = data;
    showIncomingCall(data);
    playRingtone();
});

connection.on("CallInitiated", function (data) {
    currentCallId = data.callId;
    showCallingOverlay();
});

connection.on("CallAccepted", async function (data) {
    stopRingtone();
    currentCallId = data.callId;
    currentCallType = data.callType;
    hideCallingOverlay();
    await startCallSession(data.callType, true);  // true = initiator
});

connection.on("CallRejected", function (data) {
    stopRingtone();
    hideCallingOverlay();
    showCallMessage("Call was declined", "error");
    resetToPreCall();
});

connection.on("CallEnded", function (data) {
    stopRingtone();
    endCallLocal("Call ended");
});

connection.on("ReceiveOffer", async function (data) {
    currentCallId = data.callId;
    await handleRemoteOffer(data.sdp, data.senderId);
});

connection.on("ReceiveAnswer", async function (data) {
    if (peerConnection) {
        await peerConnection.setRemoteDescription(
            new RTCSessionDescription({ type: 'answer', sdp: data.sdp }));
    }
});

connection.on("ReceiveIceCandidate", async function (data) {
    if (peerConnection && data.candidate) {
        try {
            await peerConnection.addIceCandidate(
                new RTCIceCandidate(JSON.parse(data.candidate)));
        } catch (e) {
            console.error('ICE error:', e);
        }
    }
});

connection.on("ParticipantMuted", function (data) {
    const badge = document.getElementById('remoteMutedBadge');
    if (badge) badge.style.display = data.isMuted ? 'block' : 'none';
});

connection.on("ParticipantVideoToggled", function (data) {
    const remoteVideo = document.getElementById('remoteVideo');
    const fallback = document.getElementById('remoteAvatarFallback');
    if (data.isVideoOff) {
        if (remoteVideo) remoteVideo.style.display = 'none';
        if (fallback) fallback.style.display = 'flex';
    } else {
        if (remoteVideo) remoteVideo.style.display = 'block';
        if (fallback) fallback.style.display = 'none';
    }
});

// ── Call Actions ──────────────────────────────────────────────

function showPreCall() {
    document.getElementById('preCallArea').style.display = 'flex';
    document.getElementById('videoArea').style.display = 'none';
    document.getElementById('callControls').style.display = 'none';
}

async function startCall(callType) {
    currentCallType = callType;
    document.getElementById('preCallArea').style.display = 'none';

    try {
        localStream = await getMediaStream(callType);
        attachLocalStream();
    } catch (e) {
        showCallMessage('Could not access camera/microphone', 'error');
        resetToPreCall();
        return;
    }

    await connection.invoke("InitiateCall",
        friendId, callType, currentUserName, currentUserAvatar);
}

function showIncomingCall(data) {
    document.getElementById('incomingCallerName').textContent = data.callerName;
    document.getElementById('incomingCallType').textContent =
        data.callType === 'video' ? '📹 Incoming video call' : '📞 Incoming audio call';
    document.getElementById('incomingOverlay').style.display = 'flex';
    document.getElementById('preCallArea').style.display = 'none';
}

async function acceptCall() {
    stopRingtone();
    const data = incomingCallData;
    if (!data) return;

    document.getElementById('incomingOverlay').style.display = 'none';
    currentCallType = data.callType;
    currentCallId = data.callId;

    try {
        localStream = await getMediaStream(data.callType);
        attachLocalStream();
    } catch (e) {
        showCallMessage('Could not access camera/microphone', 'error');
        return;
    }

    await connection.invoke("AcceptCall", data.callerId, data.callId, data.callType);
    await startCallSession(data.callType, false);  // false = not initiator
}

function rejectCall() {
    stopRingtone();
    const data = incomingCallData;
    if (!data) return;

    document.getElementById('incomingOverlay').style.display = 'none';
    connection.invoke("RejectCall", data.callerId, data.callId);
    incomingCallData = null;
    showPreCall();
}

function cancelCall() {
    connection.invoke("EndCall", friendId, currentCallId || '');
    stopRingtone();
    hideCallingOverlay();
    cleanupMedia();
    showPreCall();
}

function endCall() {
    connection.invoke("EndCall", friendId, currentCallId || '');
    endCallLocal("Call ended");
}

function endCallLocal(message) {
    stopCallTimer();
    cleanupMedia();
    cleanupPeerConnection();
    isInCall = false;
    document.getElementById('videoArea').style.display = 'none';
    document.getElementById('callControls').style.display = 'none';
    showCallMessage(message, 'info');
    setTimeout(() => resetToPreCall(), 2000);
}

function resetToPreCall() {
    document.getElementById('preCallArea').style.display = 'flex';
    document.getElementById('videoArea').style.display = 'none';
    document.getElementById('callControls').style.display = 'none';
    document.getElementById('incomingOverlay').style.display = 'none';
    currentCallId = null;
    incomingCallData = null;
}

// ── WebRTC Session ────────────────────────────────────────────

async function startCallSession(callType, isInitiator) {
    isInCall = true;
    currentCallType = callType;

    document.getElementById('videoArea').style.display = 'block';
    document.getElementById('callControls').style.display = 'flex';
    document.getElementById('preCallArea').style.display = 'none';

    if (callType === 'audio') {
        document.getElementById('localVideoWrap').style.display = 'none';
        document.getElementById('remoteAvatarFallback').style.display = 'flex';
        document.getElementById('remoteVideo').style.display = 'none';
        document.getElementById('btnVideo').style.display = 'none';
    }

    startCallTimer();
    createPeerConnection(isInitiator);

    if (isInitiator) {
        const offer = await peerConnection.createOffer();
        await peerConnection.setLocalDescription(offer);
        await connection.invoke("SendOffer", friendId, currentCallId, offer.sdp);
    }
}

async function handleRemoteOffer(sdp, senderId) {
    currentCallType = incomingCallData?.callType || 'video';

    try {
        localStream = await getMediaStream(currentCallType);
        attachLocalStream();
    } catch (e) {
        console.error('Media error:', e);
    }

    createPeerConnection(false);
    await peerConnection.setRemoteDescription(
        new RTCSessionDescription({ type: 'offer', sdp }));

    const answer = await peerConnection.createAnswer();
    await peerConnection.setLocalDescription(answer);
    await connection.invoke("SendAnswer", senderId, currentCallId, answer.sdp);

    document.getElementById('videoArea').style.display = 'block';
    document.getElementById('callControls').style.display = 'flex';
    document.getElementById('preCallArea').style.display = 'none';
    document.getElementById('incomingOverlay').style.display = 'none';
    startCallTimer();
}

function createPeerConnection(isInitiator) {
    peerConnection = new RTCPeerConnection(iceConfig);

    if (localStream) {
        localStream.getTracks().forEach(track => {
            peerConnection.addTrack(track, localStream);
        });
    }

    peerConnection.onicecandidate = async (event) => {
        if (event.candidate) {
            await connection.invoke("SendIceCandidate",
                friendId, currentCallId,
                JSON.stringify(event.candidate));
        }
    };

    peerConnection.ontrack = (event) => {
        const remoteVideo = document.getElementById('remoteVideo');
        remoteStream = event.streams[0];
        remoteVideo.srcObject = remoteStream;
        remoteVideo.style.display = 'block';
        document.getElementById('remoteAvatarFallback').style.display = 'none';
    };

    peerConnection.oniceconnectionstatechange = () => {
        console.log('ICE state:', peerConnection?.iceConnectionState);
        if (peerConnection?.iceConnectionState === 'disconnected') {
            endCallLocal("Connection lost");
        }
    };
}

// ── Media Controls ────────────────────────────────────────────

function toggleMute() {
    if (!localStream) return;
    isMuted = !isMuted;
    localStream.getAudioTracks().forEach(t => t.enabled = !isMuted);
    document.getElementById('muteIcon').textContent = isMuted ? '🔇' : '🎤';
    document.getElementById('btnMute').classList.toggle('active', isMuted);
    connection.invoke("ToggleMute", currentCallId || '', isMuted);
}

function toggleVideo() {
    if (!localStream) return;
    isVideoOff = !isVideoOff;
    localStream.getVideoTracks().forEach(t => t.enabled = !isVideoOff);
    document.getElementById('videoIcon').textContent = isVideoOff ? '📷' : '📹';
    document.getElementById('btnVideo').classList.toggle('active', isVideoOff);
    document.getElementById('localAvatarFallback').style.display = isVideoOff ? 'flex' : 'none';
    const lv = document.getElementById('localVideo');
    if (lv) lv.style.display = isVideoOff ? 'none' : 'block';
    connection.invoke("ToggleVideo", currentCallId || '', isVideoOff);
}

function toggleSpeaker() {
    isSpeakerOff = !isSpeakerOff;
    const remoteVideo = document.getElementById('remoteVideo');
    if (remoteVideo) remoteVideo.muted = isSpeakerOff;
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

function cleanupPeerConnection() {
    if (peerConnection) {
        peerConnection.close();
        peerConnection = null;
    }
}

function showCallingOverlay() {
    document.getElementById('callingOverlay').style.display = 'flex';
    document.getElementById('preCallArea').style.display = 'none';
}

function hideCallingOverlay() {
    document.getElementById('callingOverlay').style.display = 'none';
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

function showCallMessage(msg, type) {
    const existing = document.getElementById('callMessage');
    if (existing) existing.remove();

    const el = document.createElement('div');
    el.id = 'callMessage';
    el.className = `call-message ${type}`;
    el.textContent = msg;
    document.getElementById('callContainer').appendChild(el);
    setTimeout(() => el.remove(), 3000);
}

let ringtoneInterval = null;

function playRingtone() {
    // Visual pulse on incoming overlay
    const overlay = document.getElementById('incomingOverlay');
    if (overlay) overlay.classList.add('ringing');
}

function stopRingtone() {
    const overlay = document.getElementById('incomingOverlay');
    if (overlay) overlay.classList.remove('ringing');
}

// ── Init ──────────────────────────────────────────────────────

window.addEventListener('beforeunload', () => {
    if (isInCall && currentCallId) {
        connection.invoke("EndCall", friendId, currentCallId);
    }
    cleanupMedia();
});