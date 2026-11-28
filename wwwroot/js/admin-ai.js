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

    // ---- Auto-fill from photo ----
    const photoBtn = document.getElementById('ai-photo');
    const photoResult = document.getElementById('ai-photo-result');
    let undo = null;

    // Shrinks the photo in the browser (max 768 px): the vision model reads it much faster and still recognises the car.
    const resized = file => new Promise((resolve, reject) => {
        const img = new Image();
        img.onload = () => {
            const scale = Math.min(1, 768 / Math.max(img.width, img.height));
            const canvas = document.createElement('canvas');
            canvas.width = Math.round(img.width * scale);
            canvas.height = Math.round(img.height * scale);
            canvas.getContext('2d').drawImage(img, 0, 0, canvas.width, canvas.height);
            URL.revokeObjectURL(img.src);
            resolve(canvas.toDataURL('image/jpeg', 0.9));
        };
        img.onerror = () => reject(new Error('This file is not an image the browser can read.'));
        img.src = URL.createObjectURL(file);
    });

    photoBtn?.addEventListener('click', async () => {
        const file = form.querySelector('[name="ImageFile"]')?.files?.[0];
        const url = field('ImageUrl').value.trim();
        if (!file && !url) { photoResult.innerHTML = '<div class="ai-note ai-note-warn">Choose a photo first.</div>'; return; }
        try {
            const body = file ? { imageBase64: await resized(file) } : { imageUrl: url };
            const facts = await post('/Admin/AiTools/Photo', body, photoBtn);
            if (!facts.isCar) {
                photoResult.innerHTML = `<div class="ai-note ai-note-warn">${escapeHtml(facts.note || "The photo doesn't seem to show a car.")}</div>`;
                return;
            }

            // Fill the form, remembering the old values so the admin can undo.
            const map = { Make: facts.make, Model: facts.model, Year: facts.year, BodyType: facts.bodyType, FuelType: facts.fuelType, Seats: facts.seats, Color: facts.color };
            undo = [];
            const filled = [];
            for (const [name, value] of Object.entries(map)) {
                const input = field(name);
                if (value === null || value === undefined || !input) continue;
                undo.push([input, input.value]);
                input.value = value;
                input.classList.add('ai-filled');
                filled.push(`${name.replace('Type', ' type')}: <strong>${escapeHtml(value)}</strong>`);
            }
            photoResult.innerHTML = `
                <div class="ai-note ai-note-${facts.confidence === 'low' ? 'warn' : 'ok'}">
                    <div class="mb-1"><i class="bi bi-stars me-1"></i>Filled from the photo (${escapeHtml(facts.confidence)} confidence) - please check before saving:</div>
                    <div>${filled.join(' · ') || 'nothing could be recognised'}</div>
                    ${facts.note ? `<div class="mt-1">${escapeHtml(facts.note)}</div>` : ''}
                    <button type="button" class="btn btn-link btn-sm p-0 mt-1" id="ai-photo-undo">Undo</button>
                </div>`;
        } catch (e) {
            photoResult.innerHTML = `<div class="ai-note ai-note-error">${escapeHtml(e.message)}</div>`;
        }
    });

    photoResult?.addEventListener('click', e => {
        if (e.target.id !== 'ai-photo-undo' || !undo) return;
        undo.forEach(([input, value]) => { input.value = value; input.classList.remove('ai-filled'); });
        undo = null;
        photoResult.innerHTML = '';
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
