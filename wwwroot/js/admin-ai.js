// AI tools on the admin car form: description writer and price suggestion.
(() => {
    const form = document.querySelector('form[enctype="multipart/form-data"]');
    if (!form) return;
    const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const field = name => form.querySelector(`[name="Car.${name}"]`);
    const num = name => { const v = parseFloat(field(name)?.value); return Number.isFinite(v) ? v : null; };
    const money = n => '$' + Math.round(n).toLocaleString('en-US');
    const escapeHtml = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    // The current form values, sent to the AI tools.
    const facts = () => ({
        make: field('Make').value.trim(), model: field('Model').value.trim(), year: num('Year'),
        bodyType: field('BodyType').value, fuelType: field('FuelType').value, transmission: field('Transmission').value,
        mileage: num('Mileage'), seats: num('Seats'), color: field('Color').value.trim(), listingType: field('ListingType').value,
        price: num('Price'), dailyRate: num('DailyRate'), style: document.getElementById('ai-style')?.value,
    });

    async function post(url, body, button) {
        button.classList.add('is-busy');
        button.disabled = true;
        try {
            const res = await fetch(url, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', RequestVerificationToken: token },
                body: JSON.stringify(body),
            });
            const data = await res.json().catch(() => ({}));
            if (!res.ok) throw new Error(data.error || 'Something went wrong. Please try again.');
            return data;
        } finally {
            button.classList.remove('is-busy');
            button.disabled = false;
        }
    }

    // ---- Description writer ----
    const describeBtn = document.getElementById('ai-describe');
    const note = document.getElementById('ai-describe-note');
    const showNote = (html, kind) => { note.className = `ai-note ai-note-${kind}`; note.innerHTML = html; };

    describeBtn?.addEventListener('click', async () => {
        const textarea = field('Description');
        if (textarea.value.trim() && !confirm('Replace the current description with an AI-written one?')) return;
        try {
            const data = await post('/Admin/AiTools/Description', { facts: facts() }, describeBtn);
            textarea.value = data.text;
            textarea.dispatchEvent(new Event('input'));
            if (data.warnings?.length)
                showNote(`<i class="bi bi-exclamation-triangle me-1"></i>Please review: ${data.warnings.map(escapeHtml).join('; ')}.`, 'warn');
            else
                showNote('<i class="bi bi-shield-check me-1"></i>Written by AI and checked against the car details: no invented numbers or equipment. Feel free to edit it.', 'ok');
        } catch (e) {
            showNote(`<i class="bi bi-x-circle me-1"></i>${escapeHtml(e.message)}`, 'error');
        }
    });

    // ---- Price suggestion ----
    const priceBtn = document.getElementById('ai-price');
    const priceResult = document.getElementById('ai-price-result');

    function card(est, title, target, suffix) {
        if (!est) return `<div class="col-md-6"><div class="ai-price-card text-muted small">${title}: not enough similar cars.</div></div>`;
        const rows = est.comparables.map(c => `
            <li><a href="/Cars/Details/${c.id}" target="_blank">${escapeHtml(c.title)}</a>
                <span>${money(c.price)}${suffix} → <strong>${money(c.adjustedPrice)}${suffix}</strong> · ${c.similarityPercent}% similar</span></li>`).join('');
        return `
            <div class="col-md-6"><div class="ai-price-card">
                <div class="d-flex justify-content-between align-items-start gap-2">
                    <div><div class="small text-muted">${title}</div>
                        <div class="ai-price-value">${money(est.estimate)}${suffix}</div>
                        <div class="small text-muted">range ${money(est.low)} – ${money(est.high)}${suffix} · ${est.confidence} confidence</div></div>
                    <button type="button" class="btn btn-sm btn-outline-dark" data-apply="${target}" data-value="${est.estimate}">Use</button>
                </div>
                ${est.confidence === 'Low' ? '<div class="ai-note ai-note-warn mt-2 mb-0"><i class="bi bi-info-circle me-1"></i>No really similar car in your inventory yet - treat this as a rough guide.</div>' : ''}
                <details class="mt-2"><summary class="small">Based on ${est.comparables.length} similar cars (adjusted for year &amp; mileage)</summary>
                    <ul class="ai-comparables">${rows}</ul></details>
            </div></div>`;
    }

    priceBtn?.addEventListener('click', async () => {
        try {
            const data = await post('/Admin/AiTools/Price', { facts: facts(), carId: window.carId }, priceBtn);
            const type = field('ListingType').value;
            priceResult.innerHTML =
                (type !== 'Rent' ? card(data.sale, 'Suggested sale price', 'Price', '') : '') +
                (type !== 'Sale' ? card(data.rent, 'Suggested daily rate', 'DailyRate', '/day') : '');
        } catch (e) {
            priceResult.innerHTML = `<div class="col-12"><div class="ai-note ai-note-error">${escapeHtml(e.message)}</div></div>`;
        }
    });

    priceResult?.addEventListener('click', e => {
        const btn = e.target.closest('[data-apply]');
        if (!btn) return;
        const input = field(btn.dataset.apply);
        input.value = btn.dataset.value;
        input.dispatchEvent(new Event('change'));
        btn.textContent = 'Applied ✓';
    });
})();
