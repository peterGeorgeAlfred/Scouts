self.importScripts('./service-worker-assets.js');
const cacheName = 'scouts-cache-' + self.assetsManifest.version;
const offlineAssets = self.assetsManifest.assets
    .filter(asset => /\.(dll|pdb|wasm|html|js|json|css|png|jpg|jpeg|gif|ico|svg|woff|woff2|ttf)$/.test(asset.url))
    .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));
self.addEventListener('install', event => event.waitUntil(caches.open(cacheName).then(cache => cache.addAll(offlineAssets))));
self.addEventListener('activate', event => event.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(key => key.startsWith('scouts-cache-') && key !== cacheName).map(key => caches.delete(key))))));
self.addEventListener('fetch', event => {
    if (event.request.method !== 'GET' || new URL(event.request.url).pathname.startsWith('/api/') || new URL(event.request.url).pathname.startsWith('/identity/')) return;
    event.respondWith(caches.match(event.request).then(cached => cached || fetch(event.request).catch(() => caches.match('index.html'))));
});
