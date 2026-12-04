/* Playwright rendering/interaction acceptance with synthetic API fixtures, no live DB.
   Build FE with VITE_{API,ASSISTANT_API}_BASE_URL=https://assistant-contract.test.
   node tests/frontend/assistant-parking-contract.browser.cjs <dist> <evidence-dir>
   PLAYWRIGHT_MODULE may point to an existing playwright/playwright-core installation.
   CHROME_PATH may select an existing Chrome executable. No TLS bypass is enabled. */
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs/promises');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'playwright');
const origin = 'https://assistant-contract.test';
const conversationId = '90000000-0000-4000-8000-000000000001';
const reservationId = '90000000-0000-4000-8000-000000000002';
const requestId = '90000000-0000-4000-8000-000000000003';
const now = new Date().toISOString();
const conversation = { id: conversationId, title: 'Fixture parking', locale: 'vi', revision: 2,
  createdAt: now, lastMessageAt: now, expiresAt: null };
const message = { id: requestId, sequence: 2, role: 'assistant', content: 'Fixture parking results',
  createdAt: now, clientMessageId: requestId, outcome: 'answered', sources: [], actions: [], mode: 'system', cards: [] };
function card(kind, quality, count, minimum, name, freshness = 'fresh') {
  return { type: 'parking', vehicleType: 'CAR', asOf: now,
    ...(kind === 'interval' ? { startAt: now, endAt: new Date(Date.now() + 7200000).toISOString() } : {}),
    parking: { siteId: '22222222-2222-4222-8222-222222222222', name, address: 'Synthetic address', distanceMeters: 120,
      availability: { kind, availableCount: count, minimumAvailableCount: minimum, countQuality: quality,
        asOf: now, reason: quality === 'unknown' ? 'unknown' : null },
      price: { kind: kind === 'interval' ? 'estimate' : 'tariff', amountVnd: kind === 'interval' ? 20000 : 10000,
        billingUnit: kind === 'interval' ? 'total' : 'hour', policyVersion: 1, asOf: now },
      fieldStatus: { availability: { freshness }, price: { freshness: 'fresh' } } } };
}
function cards(kind) {
  return [card(kind, 'exact', 3, 3, 'Exact'), card(kind, 'lowerBound', null, 3, 'Minimum'),
    card(kind, 'unknown', null, null, 'Unknown', 'unknown'), card(kind, 'lowerBound', null, 0, 'Minimum zero'),
    card(kind, 'lowerBound', null, 3, 'Stale', 'stale'), card(kind, null, 3, null, 'Legacy')];
}
async function scenario(browser, viewport, role, dist, evidence, results) {
  const page = await browser.newPage({ viewport, serviceWorkers: 'block' });
  page.setDefaultTimeout(15000);
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  const listPath = '/api/assistant/conversations';
  const messagesPath = `${listPath}/${conversationId}/messages`;
  const reservation = { type: 'reservation', reservation: { id: reservationId, status: 'CONFIRMED', asOf: now,
    vehicle: { displayLabel: 'Synthetic CAR' }, startAt: now, endAt: new Date(Date.now() + 7200000).toISOString() } };
  let history = [{ ...message, cards: [...cards('current'), reservation], actions: [{ type: 'view_reservation', reservationId }] }];
  let guestCase = 'current', detailCalls = 0;
  if (role === 'driver') await page.addInitScript(() => {
    sessionStorage.setItem('sp_access_token', 'synthetic-driver');
    sessionStorage.setItem('sp_access_expires_at', '9999999999999');
    sessionStorage.setItem('sp_refresh_token', 'synthetic-refresh');
  });
  await page.route('**/*', async route => {
    const request = route.request(), url = new URL(request.url()), pathname = url.pathname;
    if (url.origin !== origin) return route.abort();
    const ok = data => route.fulfill({ json: { success: true, data } });
    if (pathname === '/api/auth/me') return role === 'driver'
      ? ok({ userId: 'synthetic-driver', role: 'driver', email: 'driver@example.test', fullName: 'Fixture Driver', onboardingComplete: true })
      : route.fulfill({ status: 401, json: { success: false } });
    if (pathname === '/api/assistant/status') return ok({ enabled: true, guestFaq: true });
    if (pathname === '/api/assistant/capabilities') return ok({ enabled: true, features: { searchParking: true, readMyReservations: true } });
    if (pathname === '/api/assistant/guest/messages') {
      assert.equal(request.headers().authorization, undefined);
      return ok({ content: `Fixture ${guestCase}`, mode: 'system', outcome: guestCase === 'dependency' ? 'dependency_unavailable' : guestCase === 'empty' ? 'empty' : 'answered',
        cards: ['current', 'interval'].includes(guestCase) ? cards(guestCase) : [], actions: [] });
    }
    if (pathname === listPath) return ok({ items: [conversation], nextCursor: null });
    if (pathname === messagesPath) {
      assert.equal(request.headers().authorization, 'Bearer synthetic-driver');
      if (request.method() === 'POST') {
        const body = request.postDataJSON();
        const list = body.message === 'Lịch đặt của tôi';
        if (!list) { assert.equal(body.message, `reservation details ${reservationId}`); detailCalls++; }
        conversation.revision += 2;
        history = [{ ...message, content: list ? 'Fixture reservations refreshed' : 'Fixture detail refreshed',
          cards: [reservation], actions: list ? [{ type: 'view_reservation', reservationId }] : [], sequence: conversation.revision }];
        return ok({ requestId, conversationId, clientMessageId: body.clientMessageId, state: 'completed', revision: conversation.revision, answer: history[0], requestError: null });
      }
      return ok({ conversation, items: history, nextCursor: null, activeRequestClientMessageId: null });
    }
    if (pathname.startsWith('/api/')) return route.fulfill({ status: 404, json: { success: false } });
    const file = path.resolve(dist, '.' + (path.extname(pathname) ? pathname : '/index.html'));
    if (!file.startsWith(dist + path.sep)) return route.abort();
    return route.fulfill({ path: file }).catch(() => route.abort());
  });
  try {
    await page.goto(origin, { waitUntil: 'domcontentloaded' });
    await page.getByRole('button', { name: role === 'guest' ? 'Open SmartParking AI' : 'Trợ lý · Lịch sử', exact: true }).click();
    const panel = page.getByRole('region', { name: role === 'guest' ? 'SmartParking AI conversation' : 'Trợ lý SmartParking', exact: true });
    if (role === 'guest') {
      for (guestCase of ['current', 'interval', 'empty', 'dependency']) {
        const before = await panel.locator('article').count();
        await panel.getByRole('textbox', { name: 'Message SmartParking AI', exact: true }).fill('tìm bãi ô tô');
        await panel.getByRole('button', { name: 'Send message', exact: true }).click();
        await panel.getByText(`Fixture ${guestCase}`, { exact: true }).waitFor();
        if (['current', 'interval'].includes(guestCase)) {
          const exactPattern = guestCase === 'current' ? /Có thể tiếp nhận thêm 3 xe/ : /Có thể đặt cho toàn bộ khung giờ: 3 xe/;
          const exact = await panel.locator('article').nth(before).textContent();
          assert.match(exact, exactPattern);
          assert.doesNotMatch(exact, /Ít nhất/);
          assert.match(await panel.locator('article').nth(before + 2).textContent(), /Chưa xác định.*không có nghĩa là hết chỗ/);
          const legacy = await panel.locator('article').nth(before + 5).textContent();
          assert.match(legacy, exactPattern);
          assert.doesNotMatch(legacy, /Ít nhất/);
          const group = panel.locator('article').nth(before + 1);
          assert.match(await group.textContent(), /Ít nhất 3.*không phải số chỗ chính xác/);
          const zero = panel.locator('article').nth(before + 3);
          assert.match(await zero.textContent(), /Chưa xác định.*không có nghĩa là hết chỗ/);
          assert.match(await panel.locator('article').nth(before + 4).textContent(), /đã cũ/);
          assert.match(await group.textContent(), guestCase === 'current' ? /Giá theo giờ:.*giờ/ : /Ước tính tổng cho cả khung giờ/);
        } else assert.equal(await panel.locator('article').count(), before);
        results.push({ role, viewport, case: guestCase, passed: true });
      }
    } else {
      await panel.getByText('Fixture parking results', { exact: true }).waitFor();
      await panel.getByText(/Ít nhất 3.*không phải số chỗ chính xác/).waitFor();
      await panel.getByText(/Chưa xác định.*không có nghĩa là hết chỗ/).first().waitFor();
      await panel.getByText('Synthetic CAR', { exact: true }).waitFor();
      results.push({ role, viewport, case: 'history parking and reservation cards', passed: true });
      assert.equal(await panel.getByRole('button', { name: 'Xem chi tiết mới nhất', exact: true }).isDisabled(), true);
      await panel.getByRole('textbox', { name: 'Câu hỏi', exact: true }).fill('Lịch đặt của tôi');
      await panel.getByRole('button', { name: 'Gửi', exact: true }).click();
      await panel.getByText('Fixture reservations refreshed', { exact: true }).waitFor();
      results.push({ role, viewport, case: 'reservation list refresh', passed: true });
      await panel.getByRole('button', { name: 'Xem chi tiết mới nhất', exact: true }).click();
      await panel.getByText('Fixture detail refreshed', { exact: true }).waitFor();
      assert.equal(detailCalls, 1);
      results.push({ role, viewport, case: 'reservation detail refresh', passed: true });
    }
    assert.deepEqual(errors, []);
    if (role === 'guest') await panel.getByText(/Ít nhất 3.*không phải số chỗ chính xác/).last().scrollIntoViewIfNeeded();
    await page.screenshot({ path: path.join(evidence, `${role}-${viewport.width}.png`) });
  } finally { await page.close(); }
}
(async () => {
  const dist = path.resolve(process.argv[2]), evidence = path.resolve(process.argv[3]);
  await fs.mkdir(evidence, { recursive: true });
  const browser = await chromium.launch({ headless: true, ...(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {}) });
  const results = [];
  try {
    for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }])
      for (const role of ['guest', 'driver']) await scenario(browser, viewport, role, dist, evidence, results);
    await fs.writeFile(path.join(evidence, 'results.json'), JSON.stringify({ scope: 'Playwright real FE with synthetic API fixtures; live Operations TLS is unverified', results }, null, 2));
    console.log(`PASS: ${results.length} Playwright scenario groups, desktop/mobile Guest and Driver; fixture API only.`);
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
