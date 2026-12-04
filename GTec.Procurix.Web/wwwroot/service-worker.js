importScripts('/pwa/js/opening-photo-capture-sync.js?v=653');
const CACHE_NAME = 'gtec-hub-shell-v655';
const OPENING_CAPTURE_CACHE = 'gtec-opening-capture-shell-v654';
const OPENING_CAPTURE_ASSETS = [
  '/pwa/opening-capture/offline.html', '/pwa/js/opening-photo-capture.js?v=654',
  '/assets/css/styles.css', '/assets/vendors/ktui/ktui.min.js'
];
const STATIC_ASSETS = [
    '/pwa/js/gtec-app.js?v=074',
  '/pwa/js/gtec-share.js?v=065',
  '/pwa/js/gtec-geolocation.js?v=065',
  '/pwa/js/gtec-camera.js?v=065',
  '/pwa/js/gtec-notification.js?v=065',
  '/pwa/js/gtec-notifications-page.js?v=065',
  '/pwa/js/gtec-header-environment.js?v=065',
  '/pwa/icons/gtec-app-192.png',
  '/pwa/icons/gtec-app-512.png',
  '/pwa/icons/gtec-app-maskable-192.png',
  '/pwa/icons/gtec-app-maskable-512.png',
  '/pwa/icons/gtec-app-180.png',
  '/pwa/icons/share-android.svg',
  '/pwa/icons/share-ios.svg?v=065',
  '/media/brand/gtec-logo-full.svg'
];

function isPwaMaterialRequest(url) {
  return url.origin === self.location.origin &&
    (/^\/pwa\/(?:materials|photomanagement)(?:\/|$)/i.test(url.pathname)
      || /^\/pwa\/stocklookup\/(?:unifiedrows|positionrows|resolvescan)(?:\/|$)/i.test(url.pathname));
}

function isDesktopStockPhotoRequest(url) {
  return url.origin === self.location.origin
    && (/^\/inventory\/stocklookup\/(?:photo|productphoto)\//i.test(url.pathname)
      || /^\/product\/products\/(?:media|catalogskuphoto)\//i.test(url.pathname)
      || /^\/(?:inventory\/(?:stocklookup\/item|inventoryadmin\/details)|product\/products\/details)\/\d+\/?$/i.test(url.pathname));
}

self.addEventListener('install', event => {
  event.waitUntil(Promise.all([
    caches.open(CACHE_NAME).then(cache => cache.addAll(STATIC_ASSETS)),
    caches.open(OPENING_CAPTURE_CACHE).then(cache => cache.addAll(OPENING_CAPTURE_ASSETS))
  ]));
  self.skipWaiting();
});

self.addEventListener('activate', event => {
  event.waitUntil(
    caches.keys()
      .then(keys => Promise.all(keys.filter(key => key !== CACHE_NAME && key !== OPENING_CAPTURE_CACHE).map(key => caches.delete(key))))
      .then(async () => {
        const cache = await caches.open(CACHE_NAME);
        const requests = await cache.keys();
        await Promise.all(requests.filter(request => {
          const url = new URL(request.url);
          return isPwaMaterialRequest(url) || isDesktopStockPhotoRequest(url);
        }).map(request => cache.delete(request)));
      })
      .then(() => self.clients.claim())
  );
});

function unavailable(request) {
  const headers = { 'Cache-Control': 'no-store' };
  const message = '目前無法連線，請稍後再試。';
  if (request.mode !== 'navigate' && /application\/json/i.test(request.headers.get('Accept') || '')) {
    return Response.json({ message }, { status: 503, headers });
  }
  headers['Content-Type'] = 'text/plain; charset=utf-8';
  return new Response(message, { status: 503, headers });
}

function networkOnly(request, options) {
  return fetch(request, options).catch(() => unavailable(request));
}

async function readCache(request, cacheName) {
  try {
    return await caches.match(request, cacheName ? { cacheName } : undefined);
  } catch (error) {
    console.warn('Service worker cache read failed.', error);
  }
}

async function fetchAsset(event, cacheName, networkFirst) {
  const request = event.request;
  if (!networkFirst) {
    const cached = await readCache(request);
    if (cached) return cached;
  }

  let response;
  try {
    response = await fetch(request);
  } catch {
    const cached = networkFirst ? await readCache(request, cacheName) : undefined;
    return cached || unavailable(request);
  }

  if (response.ok && response.type === 'basic') {
    try {
      const clone = response.clone();
      const cache = await caches.open(cacheName);
      await cache.put(request, clone);
    } catch (error) {
      console.warn('Service worker cache write failed.', error);
    }
  }
  return response;
}

self.addEventListener('fetch', event => {
  const request = event.request;
  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  const path = url.pathname.toLowerCase();

  // Material details, protected photos and cart responses reflect current data and permissions.
  if (isPwaMaterialRequest(url) || isDesktopStockPhotoRequest(url) ||
      path.startsWith('/pwa/capture') || path === '/pwa/warehouse') {
    event.respondWith(networkOnly(request, { cache: 'no-store' }));
    return;
  }

  // Only the data-free capture shell is available offline.
  if (request.mode === 'navigate' && ['/pwa', '/pwa/home', '/pwa/home/index', '/pwa/openingcapture', '/pwa/openingcapture/capture'].includes(path.replace(/\/$/, ''))) {
    event.respondWith(fetch(request, { cache: 'no-store' }).catch(async () =>
      await readCache('/pwa/opening-capture/offline.html', OPENING_CAPTURE_CACHE) || unavailable(request)));
    return;
  }
  if (path.startsWith('/pwa/openingcapture') || path.startsWith('/inventory/openingimageimport')) {
    event.respondWith(networkOnly(request, { cache: 'no-store' }));
    return;
  }
  if (OPENING_CAPTURE_ASSETS.includes(url.pathname + url.search)) {
    event.respondWith(fetchAsset(event, OPENING_CAPTURE_CACHE, true));
    return;
  }

  // Dynamic PWA partials contain permission- and query-dependent HTML.
  if (path.startsWith('/pwa/') && path.endsWith('/items')) {
    event.respondWith(networkOnly(request, { cache: 'no-store' }));
    return;
  }

  if (request.mode === 'navigate' || path.startsWith('/identity/')) {
    event.respondWith(networkOnly(request));
    return;
  }

  // PWA scripts and styles use the network first so installed apps receive updates.
  const networkFirst = path.startsWith('/pwa/js/') || path.startsWith('/pwa/css/');
  event.respondWith(fetchAsset(event, CACHE_NAME, networkFirst));
});

self.addEventListener('push', event => {
  let payload = {};
  try {
    payload = event.data ? event.data.json() : {};
  } catch {
    payload = { body: event.data ? event.data.text() : '' };
  }

  const title = payload.title || 'GTec Hub';
  const options = {
    body: payload.body || '您有一則新的 GTec Hub 訊息。',
    icon: payload.icon || '/pwa/icons/gtec-app-192.png',
    badge: payload.badge || '/pwa/icons/gtec-app-192.png',
    tag: payload.tag || 'gtec-hub-push',
    silent: false,
    vibrate: [200, 100, 200],
    data: { url: payload.url || '/Pwa/Notifications' }
  };

  event.waitUntil((async () => {
    await self.registration.showNotification(title, options);
    const clientList = await clients.matchAll({ type: 'window', includeUncontrolled: true });
    clientList.forEach(client => client.postMessage({ type: 'gtec-notification-received' }));
  })());
});

self.addEventListener('notificationclick', event => {
  event.notification.close();
  const targetUrl = event.notification?.data?.url || '/Pwa/Notifications';
  event.waitUntil((async () => {
    const clientList = await clients.matchAll({ type: 'window', includeUncontrolled: true });
    for (const client of clientList) {
      if ('focus' in client) {
        await client.navigate(targetUrl);
        return client.focus();
      }
    }
    return clients.openWindow ? clients.openWindow(targetUrl) : undefined;
  })());
});
