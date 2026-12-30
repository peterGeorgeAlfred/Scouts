// KILL SWITCH for the old Blazor WebAssembly PWA service worker. Browsers that installed the WASM app on this site keep
// serving its cached files until the worker is replaced: they re-download this file, get this version, which clears
// the caches and unregisters itself. Blazor Server cannot run offline, so no service worker is registered any more.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', event => event.waitUntil((async () => {
    for (const key of await caches.keys()) await caches.delete(key);
    await self.registration.unregister();
    for (const client of await self.clients.matchAll({ type: 'window' })) client.navigate(client.url);
})()));
