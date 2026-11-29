// CarHub AI assistant chat widget.
(function () {
    const root = document.getElementById('assistant');
    if (!root) return;

    const panel = document.getElementById('assistant-panel');
    const launcher = document.getElementById('assistant-launcher');
    const messages = document.getElementById('assistant-messages');
    const welcome = document.getElementById('assistant-welcome');
    const form = document.getElementById('assistant-form');
    const input = document.getElementById('assistant-text');
    const sendBtn = document.getElementById('assistant-send');
    const token = root.querySelector('input[name="__RequestVerificationToken"]').value;
    const STORE_KEY = 'carhub-assistant';
    let busy = false;

    // The transcript is kept in sessionStorage so it survives navigating to a car page.
    // The real conversation lives on the server; this is only for display.
    let state = load() || { open: false, items: [] };

    function load() {
        try { return JSON.parse(sessionStorage.getItem(STORE_KEY)); } catch { return null; }
    }
    function save() {
        try { sessionStorage.setItem(STORE_KEY, JSON.stringify(state)); } catch { /* storage unavailable */ }
    }

    function setOpen(open) {
        state.open = open;
        panel.hidden = !open;
        launcher.setAttribute('aria-expanded', String(open));
        root.classList.toggle('is-open', open);
        if (open) setTimeout(() => input.focus(), 50);
        save();
    }

    // Minimal, safe markdown: escape everything, then allow bold, bullet lists and site-relative links only.
    const ALLOWED_LINK = /^\/(Cars\/Details\/\d+|Rentals\/Create\?carId=\d+|Purchases\/Create\?carId=\d+|Cars(\?[\w=&%.-]*)?|Home\/Contact)$/;
    function escapeHtml(s) {
        return s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    }
    function inline(s) {
        return escapeHtml(s)
            .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
            .replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (m, text, href) => {
                const url = href.replace(/&amp;/g, '&');
                return ALLOWED_LINK.test(url) ? `<a href="${escapeHtml(url)}">${text}</a>` : text;
            });
    }
    function renderMarkdown(text) {
        const out = [];
        let list = null;
        for (const raw of text.split('\n')) {
            const line = raw.trim();
            const bullet = line.match(/^(?:[-*•]|\d+\.)\s+(.*)$/);
            if (bullet) {
                if (!list) { list = []; }
                list.push(`<li>${inline(bullet[1])}</li>`);
                continue;
            }
            if (list) { out.push(`<ul>${list.join('')}</ul>`); list = null; }
            if (line === '') continue;
            const heading = line.match(/^#{1,4}\s+(.*)$/);
            out.push(heading ? `<p><strong>${inline(heading[1])}</strong></p>` : `<p>${inline(line)}</p>`);
        }
        if (list) out.push(`<ul>${list.join('')}</ul>`);
        return out.join('');
    }

    function carCard(car) {
        const price = [car.price, car.rate].filter(Boolean).map(escapeHtml).join(' · ');
        return `<a class="assistant-car" href="${escapeHtml(car.url)}">
                    <img src="${escapeHtml(car.image)}" alt="" loading="lazy" onerror="this.onerror=null;this.src='/images/car-placeholder.svg';">
                    <span><strong>${escapeHtml(car.title)}</strong><small>${price}</small></span>
                </a>`;
    }

    function addMessage(item, persist = true) {
        welcome.hidden = true;
        const el = document.createElement('div');
        el.className = `assistant-msg ${item.role}`;
        el.dir = 'auto';
        if (item.role === 'user') {
            el.innerHTML = `<div class="bubble">${escapeHtml(item.text)}</div>`;
        } else if (item.role === 'error') {
            el.innerHTML = `<div class="bubble"><i class="bi bi-exclamation-triangle me-1"></i>${escapeHtml(item.text)}</div>`;
        } else {
            const cards = (item.cars || []).map(carCard).join('');
            el.innerHTML = `<div class="bubble">${renderMarkdown(item.text)}</div>${cards ? `<div class="assistant-cars">${cards}</div>` : ''}`;
        }
        messages.appendChild(el);
        messages.scrollTop = messages.scrollHeight;
        if (persist) { state.items.push(item); save(); }
    }

    function showTyping(show) {
        let el = document.getElementById('assistant-typing');
        if (show && !el) {
            el = document.createElement('div');
            el.id = 'assistant-typing';
            el.className = 'assistant-msg bot';
            el.innerHTML = '<div class="bubble typing"><span></span><span></span><span></span></div>';
            messages.appendChild(el);
            messages.scrollTop = messages.scrollHeight;
        } else if (!show && el) {
            el.remove();
        }
    }

    async function send(text) {
        text = text.trim();
        if (!text || busy) return;
        busy = true;
        sendBtn.disabled = true;
        input.value = '';
        autoGrow();
        addMessage({ role: 'user', text });
        showTyping(true);

        try {
            const res = await fetch(root.dataset.chatUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
                body: JSON.stringify({ message: text }),
            });
            const data = await res.json().catch(() => ({}));
            showTyping(false);
            if (!res.ok) {
                addMessage({ role: 'error', text: data.error || t('Something went wrong. Please try again.') });
            } else {
                if (data.reset) addMessage({ role: 'error', text: t('The previous conversation got long, so I started a new one.') });
                addMessage({ role: 'bot', text: data.reply, cars: data.cars });
            }
        } catch {
            showTyping(false);
            addMessage({ role: 'error', text: t('Network error. Check your connection and try again.') });
        } finally {
            busy = false;
            sendBtn.disabled = false;
            input.focus();
        }
    }

    async function resetConversation() {
        if (busy) return;
        try {
            await fetch(root.dataset.resetUrl, { method: 'POST', headers: { 'RequestVerificationToken': token } });
        } catch { /* the transcript is cleared locally anyway */ }
        state.items = [];
        save();
        messages.querySelectorAll('.assistant-msg:not(.assistant-welcome .assistant-msg)').forEach(el => el.remove());
        welcome.hidden = false;
    }

    function autoGrow() {
        input.style.height = 'auto';
        input.style.height = Math.min(input.scrollHeight, 120) + 'px';
    }

    launcher.addEventListener('click', () => setOpen(!state.open));
    document.getElementById('assistant-close').addEventListener('click', () => setOpen(false));
    document.getElementById('assistant-reset').addEventListener('click', resetConversation);
    form.addEventListener('submit', e => { e.preventDefault(); send(input.value); });
    input.addEventListener('input', autoGrow);
    input.addEventListener('keydown', e => {
        if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(input.value); }
    });
    root.querySelectorAll('.assistant-suggestions .chip').forEach(chip =>
        chip.addEventListener('click', () => send(chip.textContent)));
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && state.open) setOpen(false); });

    state.items.forEach(item => addMessage(item, false));
    setOpen(state.open);
})();
