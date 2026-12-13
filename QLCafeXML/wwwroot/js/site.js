/* Cafe XML — progressive enhancements; server validation remains authoritative. */
const normalizeText = value => String(value ?? '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLocaleLowerCase('vi')
    .replace(/đ/g, 'd');

document.querySelectorAll('form[data-confirm]').forEach(form => {
    form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.confirm)) event.preventDefault();
    });
});

// Accessible mobile navigation: backdrop, Escape, focus containment and restoration.
const sidebar = document.getElementById('app-sidebar');
const menuToggle = document.querySelector('.mobile-menu');
const menuBackdrop = document.querySelector('.sidebar-backdrop');
const mobileNavigation = window.matchMedia('(max-width: 1024px)');

function setMenu(open, restoreFocus = false) {
    if (!sidebar || !menuToggle) return;
    const visible = Boolean(open && mobileNavigation.matches);
    document.body.classList.toggle('menu-open', visible);
    menuToggle.setAttribute('aria-expanded', String(visible));
    if (menuBackdrop) menuBackdrop.hidden = !visible;
    sidebar.inert = mobileNavigation.matches && !visible;
    if (visible) {
        requestAnimationFrame(() => sidebar.querySelector('.sidebar-close')?.focus());
    } else if (restoreFocus) {
        menuToggle.focus();
    }
}

menuToggle?.addEventListener('click', () => setMenu(!document.body.classList.contains('menu-open')));
document.querySelectorAll('[data-close-menu]').forEach(button => button.addEventListener('click', () => setMenu(false, true)));
sidebar?.querySelectorAll('nav a').forEach(link => link.addEventListener('click', () => setMenu(false)));
mobileNavigation.addEventListener('change', () => setMenu(false));
setMenu(false);

document.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
        if (document.body.classList.contains('menu-open')) setMenu(false, true);
        document.querySelectorAll('.account-menu[open]').forEach(menu => {
            menu.open = false;
            menu.querySelector('summary')?.focus();
        });
    }
    if (event.key !== 'Tab' || !sidebar || !document.body.classList.contains('menu-open')) return;
    const focusable = Array.from(sidebar.querySelectorAll('a[href], button:not([disabled]), input:not([disabled]), select:not([disabled])'))
        .filter(element => element.getClientRects().length > 0);
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last?.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first?.focus();
    }
});

document.addEventListener('click', event => {
    document.querySelectorAll('.account-menu[open]').forEach(menu => {
        if (!menu.contains(event.target)) menu.open = false;
    });
});

document.querySelectorAll('[data-toggle-password]').forEach(button => {
    button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.togglePassword);
        if (!input) return;
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-pressed', String(show));
        button.setAttribute('aria-label', show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
    });
});

document.querySelector('[data-demo-fill]')?.addEventListener('click', () => {
    const username = document.getElementById('username');
    const password = document.getElementById('password');
    if (!username || !password) return;
    username.value = 'admin';
    password.value = '12345';
    document.querySelector('.login-submit')?.focus();
});

// Keep status colours consistent without changing their readable labels.
document.querySelectorAll('.badge-status').forEach(badge => {
    if (!badge.dataset.status) badge.dataset.status = badge.textContent.trim();
});

const tableSearch = document.getElementById('table-search');
const tableCards = Array.from(document.querySelectorAll('[data-table-state]'));
const tableFilters = Array.from(document.querySelectorAll('[data-table-filter]'));
let tableFilter = 'all';

function filterTables() {
    if (!tableSearch) return;
    const query = normalizeText(tableSearch.value);
    let visible = 0;
    tableCards.forEach(card => {
        const matches = (tableFilter === 'all' || card.dataset.tableState === tableFilter)
            && normalizeText(card.dataset.tableName).includes(query);
        card.hidden = !matches;
        if (matches) visible++;
    });
    tableFilters.forEach(button => {
        const selected = button.dataset.tableFilter === tableFilter;
        button.classList.toggle('selected', selected);
        button.setAttribute('aria-pressed', String(selected));
    });
    const result = document.getElementById('table-result');
    if (result) result.textContent = `Đang hiển thị ${visible} / ${tableCards.length} bàn`;
    const empty = document.getElementById('table-empty');
    if (empty) empty.hidden = visible !== 0;
}

tableSearch?.addEventListener('input', filterTables);
tableFilters.forEach(button => button.addEventListener('click', () => {
    tableFilter = button.dataset.tableFilter;
    filterTables();
}));
document.querySelector('[data-clear-tables]')?.addEventListener('click', () => {
    tableSearch.value = '';
    tableFilter = 'all';
    filterTables();
    tableSearch.focus();
});
filterTables();
const selectedTable = document.querySelector('.service-table.is-selected');
if (selectedTable) requestAnimationFrame(() => selectedTable.scrollIntoView({block: 'center', behavior: 'auto'}));

// Menu photos use local optimized assets; a missing image gets one safe fallback.
document.querySelectorAll('img[data-menu-image]').forEach(image => {
    image.addEventListener('error', () => {
        if (!image.src.endsWith('/images/menu/placeholder.svg')) image.src = '/images/menu/placeholder.svg';
    });
    if (image.complete && image.naturalWidth === 0) image.src = '/images/menu/placeholder.svg';
});
const imageField = document.getElementById('HinhAnh');
const imagePreview = document.getElementById('menu-image-preview');
document.querySelectorAll('[data-photo-name]').forEach(button => button.addEventListener('click', () => {
    if (imageField && imagePreview) {
        imageField.value = button.dataset.photoName;
        imagePreview.src = button.dataset.photoUrl;
    }
}));
imageField?.addEventListener('input', () => {
    const name = imageField.value.trim();
    const button = Array.from(document.querySelectorAll('[data-photo-name]')).find(item => item.dataset.photoName === name);
    if (imagePreview) imagePreview.src = button?.dataset.photoUrl ?? (/^[a-zA-Z0-9_.-]{1,150}$/.test(name)
        ? '/images/menu/' + encodeURIComponent(name) : '/images/menu/placeholder.svg');
});
const orderSelect = document.getElementById('maMon');
const orderPreview = document.getElementById('order-image-preview');
function updateOrderPhoto() {
    const option = orderSelect?.selectedOptions[0];
    if (!orderPreview) return;
    orderPreview.src = option?.dataset.image ?? '/images/menu/placeholder.svg';
    orderPreview.alt = option?.textContent ?? 'Ảnh món';
}
orderSelect?.addEventListener('change', updateOrderPhoto);
updateOrderPhoto();

const quickSearch = document.getElementById('quick-drink-search');
quickSearch?.addEventListener('input', () => {
    const query = normalizeText(quickSearch.value);
    let count = 0;
    document.querySelectorAll('[data-drink-name]').forEach(card => {
        const matches = normalizeText(card.dataset.drinkName).includes(query);
        card.hidden = !matches;
        if (matches) count++;
    });
    const output = document.getElementById('quick-order-count');
    if (output) output.textContent = `${count} món phù hợp`;
    const empty = document.getElementById('quick-order-empty');
    if (empty) empty.hidden = count !== 0;
});

const cashInput = document.getElementById('cash-received');
const paymentMethod = document.getElementById('payment-method');
function updateChange() {
    const output = document.getElementById('cash-change');
    if (!cashInput || !output) return;
    const cash = Number(cashInput.value) || 0;
    const total = Number(cashInput.dataset.total) || 0;
    const transfer = paymentMethod?.value === 'Chuyển khoản';
    cashInput.disabled = transfer;
    output.classList.toggle('is-short', !transfer && cash < total);
    output.textContent = transfer ? 'Xác nhận đã nhận chuyển khoản trước khi hoàn tất.'
        : cash >= total ? 'Tiền thừa: ' + (cash - total).toLocaleString('vi-VN') + ' đ'
        : 'Khách còn thiếu: ' + (total - cash).toLocaleString('vi-VN') + ' đ';
}
cashInput?.addEventListener('input', updateChange);
paymentMethod?.addEventListener('change', updateChange);
updateChange();

document.querySelectorAll('[data-xpath]').forEach(button => button.addEventListener('click', () => {
    const field = document.getElementById('xpath');
    if (field) { field.value = button.dataset.xpath; field.focus(); }
}));
function renderXmlTree() {
    const output = document.getElementById('xml-tree');
    const input = document.getElementById('xml-content');
    if (!output || !input) return;
    output.replaceChildren();
    if (/<!DOCTYPE/i.test(input.value)) { output.textContent = 'DTD không được phép.'; return; }
    const documentXml = new DOMParser().parseFromString(input.value, 'application/xml');
    if (documentXml.querySelector('parsererror')) {
        output.textContent = 'XML sai cú pháp. Chọn Kiểm tra XSD để xem lỗi chi tiết.';
        return;
    }
    let count = 0;
    function nodeView(node) {
        if (++count > 1500) return document.createTextNode('…');
        const branch = document.createElement('details');
        const label = document.createElement('summary');
        branch.open = node === documentXml.documentElement;
        label.textContent = node.nodeName + (node.children.length ? ' (' + node.children.length + ' phần tử)' : ' - ' + node.textContent);
        branch.append(label);
        for (const child of node.children) { if (count > 1500) break; branch.append(nodeView(child)); }
        return branch;
    }
    if (documentXml.documentElement) output.append(nodeView(documentXml.documentElement));
    if (count >= 1500) {
        const note = document.createElement('p');
        note.textContent = 'Đang hiển thị tối đa 1.500 phần tử.';
        output.append(note);
    }
}
document.getElementById('refresh-xml-tree')?.addEventListener('click', renderXmlTree);
renderXmlTree();
