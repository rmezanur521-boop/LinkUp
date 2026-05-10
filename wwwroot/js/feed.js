
// ── Reaction System ───────────────────────────────────────────

const reactionEmojis = {
    Like: '👍', Love: '❤️', Haha: '😂',
    Wow: '😮', Sad: '😢', Angry: '😡'
};

let pickerTimers = {};
let pickerOpen = {};

function showReactionPicker(postId) {
    clearTimeout(pickerTimers[postId]);
    const picker = document.getElementById(`reactionPicker_${postId}`);
    if (picker) {
        picker.classList.add('visible');
        pickerOpen[postId] = true;
    }
}

function hidePicker(postId) {
    pickerTimers[postId] = setTimeout(() => {
        const picker = document.getElementById(`reactionPicker_${postId}`);
        if (picker) picker.classList.remove('visible');
        pickerOpen[postId] = false;
    }, 300);
}

function keepPicker(postId) {
    clearTimeout(pickerTimers[postId]);
}

function toggleReaction(postId, currentReaction) {
    clearTimeout(pickerTimers[postId]);
    const picker = document.getElementById(`reactionPicker_${postId}`);
    if (picker && pickerOpen[postId]) {
        picker.classList.remove('visible');
        pickerOpen[postId] = false;
        return;
    }
    if (currentReaction) {
        removeReaction(postId);
    } else {
        react(postId, 'Like');
    }
}

function react(postId, reactionType) {
    const picker = document.getElementById(`reactionPicker_${postId}`);
    if (picker) picker.classList.remove('visible');
    pickerOpen[postId] = false;

    fetch('/Reaction/React', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: `postId=${postId}&reactionType=${reactionType}`
    })
        .then(r => r.json())
        .then(data => {
            if (data.success) {
                updateReactionUI(postId, data.summary, data.totalReactions, data.userReaction);
            }
        })
        .catch(console.error);
}

function removeReaction(postId) {
    fetch('/Reaction/Remove', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: `postId=${postId}`
    })
        .then(r => r.json())
        .then(data => {
            if (data.success) {
                updateReactionUI(postId, data.summary, data.totalReactions, null);
            }
        })
        .catch(console.error);
}

function updateReactionUI(postId, summary, totalReactions, userReaction) {
    const btn = document.getElementById(`reactBtn_${postId}`);
    const emojiEl = document.getElementById(`reactBtnEmoji_${postId}`);
    const labelEl = document.getElementById(`reactBtnLabel_${postId}`);
    const countEl = document.getElementById(`reactionCount_${postId}`);
    const statsEl = document.getElementById(`reactionStats_${postId}`);

    if (userReaction) {
        btn.classList.add('reacted');
        btn.dataset.reaction = userReaction;
        emojiEl.textContent = reactionEmojis[userReaction] || '👍';
        labelEl.textContent = userReaction;
    } else {
        btn.classList.remove('reacted');
        btn.dataset.reaction = '';
        btn.setAttribute('onclick', `toggleReaction(${postId}, null)`);
        emojiEl.textContent = '👍';
        labelEl.textContent = 'Like';
    }

    btn.setAttribute('onclick', `toggleReaction(${postId}, ${userReaction ? "'" + userReaction + "'" : 'null'})`);

    if (totalReactions > 0 && summary.length > 0) {
        const topEmojis = summary.slice(0, 3).map(s => s.emoji).join('');
        if (statsEl) {
            statsEl.innerHTML = `
                <span class="reaction-preview">${topEmojis}</span>
                <span class="reaction-count" id="reactionCount_${postId}">${totalReactions}</span>`;
        }
    } else {
        if (statsEl) statsEl.innerHTML = '';
    }
}

// ── Comment System ────────────────────────────────────────────

function toggleComments(postId) {
    const section = document.getElementById(`commentSection_${postId}`);
    if (section) {
        section.style.display = section.style.display === 'none' ? 'block' : 'none';
    }
}

function handleCommentKey(event, postId) {
    if (event.key === 'Enter' && !event.shiftKey) {
        event.preventDefault();
        submitComment(postId, null);
    }
}

function handleReplyKey(event, postId, commentId) {
    if (event.key === 'Enter' && !event.shiftKey) {
        event.preventDefault();
        submitComment(postId, commentId);
    }
}

function submitComment(postId, parentCommentId) {
    let inputEl;
    let content;

    if (parentCommentId) {
        inputEl = document.getElementById(`replyText_${parentCommentId}`);
    } else {
        inputEl = document.getElementById(`commentInput_${postId}`);
    }

    if (!inputEl) return;
    content = inputEl.value.trim();
    if (!content) return;

    const body = parentCommentId
        ? `postId=${postId}&content=${encodeURIComponent(content)}&parentCommentId=${parentCommentId}`
        : `postId=${postId}&content=${encodeURIComponent(content)}`;

    fetch('/Comment/Add', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body
    })
        .then(r => r.json())
        .then(data => {
            if (data.success) {
                inputEl.value = '';
                appendComment(data.comment, postId, parentCommentId);
                updateCommentCount(postId, data.commentCount);

                if (parentCommentId) {
                    const replyWrap = document.getElementById(`replyInput_${parentCommentId}`);
                    if (replyWrap) replyWrap.style.display = 'none';
                }
            }
        })
        .catch(console.error);
}

function appendComment(comment, postId, parentCommentId) {
    const timeAgo = getRelativeTime(new Date(comment.createdAt));
    const avatarHtml = comment.authorProfilePicture
        ? `<img src="/uploads/profile-pictures/${comment.authorProfilePicture}" alt="${comment.authorName}" />`
        : `<span>${comment.authorName[0]}</span>`;

    const html = `
        <div class="comment-item ${parentCommentId ? 'reply-item' : ''}" id="comment_${comment.id}">
            <div class="comment-avatar ${parentCommentId ? 'sm' : ''}">
                ${avatarHtml}
            </div>
            <div class="comment-body">
                <div class="comment-bubble" id="commentBubble_${comment.id}">
                    <a href="/Profile/Index/${comment.authorId}" class="comment-author">
                        ${escapeHtml(comment.authorName)}
                    </a>
                    <p class="comment-text" id="commentText_${comment.id}">
                        ${escapeHtml(comment.content)}
                    </p>
                </div>
                <div class="comment-meta">
                    <span class="comment-time">${timeAgo}</span>
                    <button class="comment-action-link"
                        onclick="showReplyInput(${comment.id}, ${postId})">Reply</button>
                    ${comment.isOwnComment
            ? `<button class="comment-action-link" onclick="editComment(${comment.id})">Edit</button>` : ''}
                    ${comment.isOwnComment || comment.isPostOwner
            ? `<button class="comment-action-link danger"
                              onclick="deleteComment(${comment.id}, ${postId})">Delete</button>` : ''}
                </div>
                <div class="reply-input-wrap" id="replyInput_${comment.id}" style="display:none">
                    <textarea class="comment-input sm" id="replyText_${comment.id}"
                        placeholder="Write a reply..." rows="1"
                        onkeydown="handleReplyKey(event, ${postId}, ${comment.id})"></textarea>
                    <button class="comment-send-btn sm"
                        onclick="submitComment(${postId}, ${comment.id})">➤</button>
                </div>
                <div class="replies-list" id="replies_${comment.id}"></div>
            </div>
        </div>`;

    if (parentCommentId) {
        const repliesList = document.getElementById(`replies_${parentCommentId}`);
        if (repliesList) {
            repliesList.style.display = 'block';
            repliesList.insertAdjacentHTML('beforeend', html);
        }
    } else {
        const commentsList = document.getElementById(`commentsList_${postId}`);
        if (commentsList) commentsList.insertAdjacentHTML('beforeend', html);
    }
}

function showReplyInput(commentId, postId) {
    const wrap = document.getElementById(`replyInput_${commentId}`);
    if (wrap) {
        wrap.style.display = wrap.style.display === 'none' ? 'flex' : 'none';
        const input = document.getElementById(`replyText_${commentId}`);
        if (input) input.focus();
    }
}

function toggleReplies(commentId) {
    const replies = document.getElementById(`replies_${commentId}`);
    const btn = document.getElementById(`viewRepliesBtn_${commentId}`);
    if (replies) {
        const isHidden = replies.style.display === 'none';
        replies.style.display = isHidden ? 'block' : 'none';
        if (btn) btn.textContent = isHidden ? '↩ Hide replies' : '↩ View replies';
    }
}

function editComment(commentId) {
    const textEl = document.getElementById(`commentText_${commentId}`);
    const bubble = document.getElementById(`commentBubble_${commentId}`);
    if (!textEl || !bubble) return;

    const currentText = textEl.textContent.trim();
    bubble.innerHTML = `
        <textarea class="comment-input edit-inline" id="editInput_${commentId}"
                  rows="2">${currentText}</textarea>
        <div style="display:flex;gap:6px;margin-top:6px">
            <button class="comment-send-btn sm" onclick="saveEditComment(${commentId})">Save</button>
            <button class="comment-action-link" onclick="cancelEditComment(${commentId}, '${escapeHtml(currentText).replace(/'/g, "\\'")}')">Cancel</button>
        </div>`;
}

function saveEditComment(commentId) {
    const input = document.getElementById(`editInput_${commentId}`);
    if (!input) return;
    const content = input.value.trim();
    if (!content) return;

    fetch('/Comment/Edit', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: `commentId=${commentId}&content=${encodeURIComponent(content)}`
    })
        .then(r => r.json())
        .then(data => {
            if (data.success) {
                const bubble = document.getElementById(`commentBubble_${commentId}`);
                if (bubble) {
                    bubble.innerHTML = `
                    <p class="comment-text" id="commentText_${commentId}">${escapeHtml(content)}</p>
                    <span class="comment-edited">edited</span>`;
                }
            }
        });
}

function cancelEditComment(commentId, originalText) {
    const bubble = document.getElementById(`commentBubble_${commentId}`);
    if (bubble) {
        bubble.innerHTML = `<p class="comment-text" id="commentText_${commentId}">${originalText}</p>`;
    }
}

function deleteComment(commentId, postId) {
    if (!confirm('Delete this comment?')) return;

    fetch('/Comment/Delete', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: `commentId=${commentId}&postId=${postId}`
    })
        .then(r => r.json())
        .then(data => {
            if (data.success) {
                const el = document.getElementById(`comment_${commentId}`);
                if (el) el.remove();
                updateCommentCount(postId, data.commentCount);
            }
        });
}

function updateCommentCount(postId, count) {
    const el = document.getElementById(`commentCount_${postId}`);
    if (el) el.textContent = count;
}

// ── Post Box ──────────────────────────────────────────────────

function expandPostBox() {
    const expanded = document.getElementById('postBoxExpanded');
    if (expanded) {
        expanded.style.display = 'block';
    }
}

function previewPostImage(input) {
    const wrap = document.getElementById('imagePreviewWrap');
    const img = document.getElementById('imagePreview');
    if (input.files && input.files[0]) {
        const reader = new FileReader();
        reader.onload = function (e) {
            img.src = e.target.result;
            wrap.style.display = 'block';
        };
        reader.readAsDataURL(input.files[0]);
    }
}

function removeImagePreview() {
    const wrap = document.getElementById('imagePreviewWrap');
    const img = document.getElementById('imagePreview');
    const fileInput = document.getElementById('ImageFile');
    if (wrap) wrap.style.display = 'none';
    if (img) img.src = '';
    if (fileInput) fileInput.value = '';
}

function removeImagePreview() {
    document.getElementById('imagePreviewWrap').style.display = 'none';
    document.getElementById('imagePreview').src = '';
    document.getElementById('ImageFile').value = '';
}

// ── Post Options Dropdown ─────────────────────────────────────

function toggleOptions(postId) {
    const dropdown = document.getElementById(`options_${postId}`);
    if (dropdown) dropdown.classList.toggle('open');
}

document.addEventListener('click', function (e) {
    if (!e.target.closest('.post-options')) {
        document.querySelectorAll('.options-dropdown.open')
            .forEach(d => d.classList.remove('open'));
    }
});

// ── Utilities ─────────────────────────────────────────────────
function getAntiForgeryToken() {
    // Try inside the create post form first
    const formToken = document.querySelector('#createPostForm input[name="__RequestVerificationToken"]');
    if (formToken) return formToken.value;

    // Try any token on the page
    const anyToken = document.querySelector('input[name="__RequestVerificationToken"]');
    if (anyToken) return anyToken.value;

    return '';
}

function escapeHtml(text) {
    const d = document.createElement('div');
    d.appendChild(document.createTextNode(String(text)));
    return d.innerHTML;
}

function initRelativeTimes() {
    document.querySelectorAll('[data-time]').forEach(el => {
        const date = new Date(el.dataset.time);
        el.textContent = getRelativeTime(date);
        el.title = date.toLocaleString();
    });
}

function getRelativeTime(date) {
    const now = new Date();
    const diff = Math.floor((now - date) / 1000);
    if (diff < 60) return 'just now';
    if (diff < 3600) return `${Math.floor(diff / 60)}m ago`;
    if (diff < 86400) return `${Math.floor(diff / 3600)}h ago`;
    if (diff < 604800) return `${Math.floor(diff / 86400)}d ago`;
    return date.toLocaleDateString();
}