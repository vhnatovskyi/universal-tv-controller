const $ = id => document.getElementById(id);
let token = sessionStorage.getItem('tvremote-token') || '';
let pairing = null;
let expires = 0;
let profiles = [];
let busy = false;
function status(message, error = false) { $('status').textContent = message; $('status').classList.toggle('error', error); }
async function api(path, method = 'GET', body) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 40000);
  try {
    const response = await fetch('/api' + path, { method, signal: controller.signal,
      headers: { 'X-Remote-Token': token, ...(body ? { 'Content-Type': 'application/json' } : {}) },
      body: body ? JSON.stringify(body) : undefined });
    const text = await response.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { /* Non-JSON framework errors use HTTP status below. */ }
    if (!response.ok) {
      if (response.status === 401) logout();
      throw new Error(data?.error || `Помилка сервера (${response.status})`);
    }
    return data;
  } catch (error) {
    if (error.name === 'AbortError') throw new Error('Сервер не відповів вчасно. Перевір з’єднання.');
    if (error instanceof TypeError) throw new Error('Немає зв’язку із сервером. Перевір Wi-Fi та адресу сервера.');
    throw error;
  } finally { clearTimeout(timer); }
}
async function run(task) {
  if (busy) return;
  busy = true; updateControls(); status('Виконується…');
  try { await task(); } catch (error) { status(error.message, true); }
  finally { busy = false; updateControls(); }
}
function selectedProfile() { return profiles.find(tv => tv.id === $('tvs').value); }
function updateControls() {
  document.querySelectorAll('button, input, select').forEach(b => b.disabled = busy);
  document.querySelectorAll('#remote button, #remote input, #profileForm button, #profileForm input, #remove')
    .forEach(b => b.disabled = busy || !selectedProfile());
  $('wake').disabled = busy || !selectedProfile()?.macAddress;
}
function fillProfile() {
  const tv = selectedProfile();
  $('profileName').value = tv?.name || '';
  $('profileAddress').value = tv?.address || '';
  $('profileMac').value = tv?.macAddress || '';
  sessionStorage.setItem('tvremote-selected', tv?.id || '');
  updateControls();
}
async function refresh(preferred) {
  profiles = await api('/tvs');
  const selected = preferred || $('tvs').value || sessionStorage.getItem('tvremote-selected');
  $('tvs').replaceChildren(...profiles.map(tv => new Option(`${tv.name} · ${tv.address}`, tv.id)));
  if (profiles.some(tv => tv.id === selected)) $('tvs').value = selected;
  if (!profiles.length) $('tvs').add(new Option('Додай перший телевізор', ''));
  $('login').hidden = true; $('workspace').hidden = false; fillProfile();
}
function logout() {
  token = ''; sessionStorage.removeItem('tvremote-token'); $('token').value = '';
  profiles = []; $('tvs').replaceChildren(); $('found').replaceChildren();
  $('tvText').value = ''; resetPair();
  $('login').hidden = false; $('workspace').hidden = true;
  status('Доступ завершено. Незавершене спарювання на сервері спливе автоматично.');
}
$('loginForm').onsubmit = e => { e.preventDefault(); run(async () => {
  token = $('token').value.trim(); await refresh(); sessionStorage.setItem('tvremote-token', token); $('token').value = ''; status('Підключено до локального сервера.');
}); };
$('logout').onclick = logout;
$('tvs').onchange = fillProfile;
$('profileForm').onsubmit = e => { e.preventDefault(); run(async () => {
  const id = $('tvs').value;
  await api(`/tvs/${id}`, 'PUT', { name: $('profileName').value, address: $('profileAddress').value, macAddress: $('profileMac').value });
  await refresh(id); status('Профіль збережено. Спарювання з тим самим ТВ залишилося.');
}); };
$('discover').onclick = () => run(async () => {
  const found = await api('/discovery', 'POST');
  $('found').replaceChildren(...found.map(tv => {
    const button = document.createElement('button'); button.textContent = `${tv.name} · ${tv.address}`;
    button.onclick = () => { $('name').value = tv.name; $('address').value = tv.address; $('name').focus(); };
    return button;
  }));
  status(found.length ? `Знайдено: ${found.length}. Обери телевізор.` : 'Пристроїв не знайдено. Спробуй IP вручну.');
});
$('pairForm').onsubmit = e => { e.preventDefault(); run(async () => {
  const result = await api('/pairings', 'POST', { name: $('name').value, address: $('address').value });
  pairing = result.id; expires = Date.parse(result.expires);
  $('pairForm').hidden = true; $('codeForm').hidden = false; $('code').value = '';
  updateExpiry(); status('Введи код з екрана телевізора протягом двох хвилин.');
}); };
function resetPair() { pairing = null; expires = 0; $('pairForm').hidden = false; $('codeForm').hidden = true; $('code').value = ''; $('pairExpiry').textContent = ''; }
function updateExpiry() {
  if (!pairing || busy) return;
  const seconds = Math.max(0, Math.ceil((expires - Date.now()) / 1000));
  $('pairExpiry').textContent = `Залишилося: ${seconds} с`;
  if (!seconds) { resetPair(); status('Час введення коду минув. Почни спарювання знову.', true); }
}
setInterval(updateExpiry, 1000);
$('codeForm').onsubmit = e => { e.preventDefault(); run(async () => {
  try {
    const tv = await api(`/pairings/${pairing}/code`, 'POST', { code: $('code').value.trim() });
    resetPair(); await refresh(tv.id); status('Телевізор спаровано. Пульт готовий.');
  } catch (error) {
    if (pairing) { try { await api(`/pairings/${pairing}`, 'DELETE'); } catch {} }
    resetPair(); throw error;
  }
}); };
$('cancelPair').onclick = () => run(async () => {
  try { await api(`/pairings/${pairing}`, 'DELETE'); } finally { resetPair(); }
  status('Спарювання скасовано.');
});
async function command(body) {
  const result = await api(`/tvs/${$('tvs').value}/commands`, 'POST', body);
  status(result?.volume !== undefined ? `Гучність: ${result.volume}` : body.action === 'setVolume' ? `Гучність ${body.volume} підтверджено телевізором.` : body.action === 'wake' ? 'Телевізор підтвердив пробудження.' : 'Команду надіслано.');
}
document.querySelectorAll('[data-action]').forEach(button => button.onclick = () => run(() => command({ action: button.dataset.action })));
document.querySelectorAll('[data-package]').forEach(button => button.onclick = () => run(() => command({ action: 'launch', package: button.dataset.package })));
document.querySelectorAll('[data-volume]').forEach(button => button.onclick = () => run(() => command({ action: 'setVolume', volume: Number(button.dataset.volume) })));
$('volumeForm').onsubmit = e => { e.preventDefault(); run(() => command({ action: 'setVolume', volume: Number($('volumeTarget').value) })); };
$('textForm').onsubmit = e => { e.preventDefault(); run(async () => { await command({ action: 'text', text: $('tvText').value }); $('tvText').value = ''; }); };
$('remove').onclick = () => {
  if (confirm('Видалити профіль? Для повторного керування знадобиться код з ТВ.')) run(async () => { await api(`/tvs/${$('tvs').value}`, 'DELETE'); await refresh(); status('Профіль видалено.'); });
};
if (token) run(async () => { await refresh(); status('Підключено до локального сервера.'); });
