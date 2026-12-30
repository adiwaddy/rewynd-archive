/* Rewynd offline shell — cache-first assets, network-first navigations. */
const CACHE = 'rewynd-archive-v2';
const CORE = [
  './',
  './index.html',
  './manifest.webmanifest',
  './favicon.svg',
  './icons/icon-192.png',
  './icons/icon-512.png',
  './icons/icon-180.png',
  './skins/era-0.webp', './skins/era-1.webp', './skins/era-2.webp', './skins/era-3.webp', './skins/era-4.webp',
  './skins/era-5.webp', './skins/era-6.webp', './skins/era-7.webp', './skins/era-8.webp', './skins/era-9.webp',
  './skins/era-10.webp', './skins/era-11.webp', './skins/era-12.webp', './skins/era-13.webp', './skins/era-14.webp',
  './maps/era-0.jpg', './maps/era-1.jpg', './maps/era-2.jpg', './maps/era-3.jpg', './maps/era-4.jpg',
  './maps/era-5.jpg', './maps/era-6.jpg', './maps/era-7.jpg', './maps/era-8.jpg', './maps/era-9.jpg',
  './maps/era-10.jpg', './maps/era-11.jpg', './maps/era-12.jpg', './maps/era-13.jpg', './maps/era-14.jpg',
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE).then((cache) => cache.addAll(CORE)).catch(() => undefined).then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((keys) => Promise.all(keys.filter((key) => key !== CACHE).map((key) => caches.delete(key))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const request = event.request;
  if (request.method !== 'GET') return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((response) => {
          const copy = response.clone();
          caches.open(CACHE).then((cache) => cache.put('./index.html', copy)).catch(() => undefined);
          return response;
        })
        .catch(async () => {
          const cache = await caches.open(CACHE);
          return (
            (await cache.match('./index.html', { ignoreSearch: true })) ||
            (await cache.match('./', { ignoreSearch: true })) ||
            Response.error()
          );
        }),
    );
    return;
  }

  event.respondWith(
    caches.match(request).then((cached) => {
      if (cached) return cached;
      return fetch(request)
        .then((response) => {
          if (response && response.ok && response.type === 'basic') {
            const copy = response.clone();
            caches.open(CACHE).then((cache) => cache.put(request, copy)).catch(() => undefined);
          }
          return response;
        })
        .catch(() => cached || Response.error());
    }),
  );
});
