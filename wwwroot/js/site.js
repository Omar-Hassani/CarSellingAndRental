// Auto-dismiss flash alerts after a few seconds.
document.querySelectorAll('.toast-alert').forEach(el => {
    setTimeout(() => bootstrap.Alert.getOrCreateInstance(el).close(), 6000);
});

// Ask for confirmation on any form marked with data-confirm.
document.addEventListener('submit', e => {
    const message = e.target.dataset.confirm;
    if (message && !window.confirm(message)) e.preventDefault();
});

// Show/hide password with the eye button on the sign-in and register pages.
document.querySelectorAll('.password-toggle').forEach(btn => {
    btn.addEventListener('click', () => {
        const input = btn.parentElement.querySelector('input');
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.querySelector('i').className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
        btn.setAttribute('aria-label', show ? btn.dataset.hideLabel : btn.dataset.showLabel);
        btn.setAttribute('aria-pressed', show);
    });
});

// Sign-in / register: stop the browser suggesting saved names, e-mails and passwords.
// Chrome and Edge ignore autocomplete="off" for these fields, but they never fill or suggest
// into a read-only field. So the fields start read-only (in the markup, before any autofill runs)
// and become editable as soon as the user focuses them.
document.querySelectorAll('input[data-no-autofill]').forEach(input => {
    input.addEventListener('focus', () => input.removeAttribute('readonly'), { once: true });
});

// Live rental price calculation on the booking page.
(function () {
    const form = document.getElementById('rental-form');
    if (!form) return;

    const rate = parseFloat(form.dataset.rate);
    const start = form.querySelector('[name="StartDate"]');
    const end = form.querySelector('[name="EndDate"]');
    const daysEl = document.getElementById('sum-days');
    const totalEl = document.getElementById('sum-total');
    const fmt = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 });

    function update() {
        const s = new Date(start.value), e = new Date(end.value);
        const days = Math.round((e - s) / 86400000);
        const valid = !isNaN(days) && days > 0;
        daysEl.textContent = valid ? days : '—';
        totalEl.textContent = valid ? fmt.format(days * rate) : '—';
        if (start.value) end.min = start.value;
    }

    start.addEventListener('change', update);
    end.addEventListener('change', update);
    update();
})();

// Admin car form: show the price fields that match the listing type and preview images.
(function () {
    const type = document.getElementById('Car_ListingType');
    if (!type) return;

    const sale = document.getElementById('price-sale');
    const rent = document.getElementById('price-rent');
    function sync() {
        sale.classList.toggle('d-none', type.value === 'Rent');
        rent.classList.toggle('d-none', type.value === 'Sale');
    }
    type.addEventListener('change', sync);
    sync();

    const preview = document.getElementById('image-preview');
    const file = document.getElementById('ImageFile');
    const url = document.getElementById('Car_ImageUrl');
    file?.addEventListener('change', () => {
        if (file.files[0]) preview.src = URL.createObjectURL(file.files[0]);
    });
    url?.addEventListener('input', () => {
        if (url.value) preview.src = url.value;
    });
})();

// AI smart search: show a "Thinking…" state while the model reads the sentence.
document.querySelectorAll('[data-smart-search]').forEach(form => {
    form.addEventListener('submit', () => form.classList.add('is-busy'));
});
// Coming back with the browser's Back button shouldn't leave the button spinning.
window.addEventListener('pageshow', () => document.querySelectorAll('[data-smart-search]').forEach(f => f.classList.remove('is-busy')));
