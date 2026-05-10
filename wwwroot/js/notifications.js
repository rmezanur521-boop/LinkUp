(function () {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/chatHub")
        .withAutomaticReconnect()
        .build();

    connection.on("ReceiveNotification", function (notif) {
        incrementNotifBadge();
        showNotifToast(notif);
    });

    connection.on("UserOnline", function (userId) {
        const dot = document.getElementById(`dot_${userId}`);
        if (dot) dot.style.display = 'block';
    });

    connection.on("UserOffline", function (userId) {
        const dot = document.getElementById(`dot_${userId}`);
        if (dot) dot.style.display = 'none';
    });

    connection.start().catch(err => console.error("SignalR:", err));

    function incrementNotifBadge() {
        const badge = document.getElementById('notifBadge');
        const sidebarBadge = document.getElementById('sidebarNotifBadge');

        if (badge) {
            badge.style.display = 'flex';
            const current = parseInt(badge.textContent) || 0;
            badge.textContent = current + 1;
        }

        if (sidebarBadge) {
            sidebarBadge.style.display = 'inline';
            const current = parseInt(sidebarBadge.textContent) || 0;
            sidebarBadge.textContent = current + 1;
        }
    }

    function showNotifToast(notif) {
        const container = document.getElementById('notifToastContainer');
        if (!container) return;

        const toast = document.createElement('div');
        toast.className = 'notif-toast';
        toast.innerHTML = `
            <span class="notif-toast-emoji">${notif.emoji || '🔔'}</span>
            <div class="notif-toast-body">
                <strong>${escapeHtml(notif.senderName)}</strong>
                <p>${escapeHtml(notif.message)}</p>
            </div>
            <button class="notif-toast-close" onclick="this.parentElement.remove()">✕</button>`;

        if (notif.link) {
            toast.style.cursor = 'pointer';
            toast.addEventListener('click', function (e) {
                if (!e.target.closest('.notif-toast-close')) {
                    window.location.href = notif.link;
                }
            });
        }

        container.appendChild(toast);

        setTimeout(() => {
            toast.classList.add('fade-out');
            setTimeout(() => toast.remove(), 400);
        }, 5000);
    }

    function escapeHtml(text) {
        const d = document.createElement('div');
        d.appendChild(document.createTextNode(String(text || '')));
        return d.innerHTML;
    }
})();