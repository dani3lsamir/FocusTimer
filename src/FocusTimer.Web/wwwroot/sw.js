// Service worker: permite abrir FocusTimer sin conexión e instalarla como app.
// Primero la red (siempre la versión más nueva) y, si no hay conexión, la copia guardada.
// Solo maneja archivos de este mismo sitio; no envía nada a ningún sitio.
const CACHE = "focustimer";

self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", e => e.waitUntil(self.clients.claim()));

self.addEventListener("fetch", e => {
  const req = e.request;
  if (req.method !== "GET" || new URL(req.url).origin !== self.location.origin) return;
  e.respondWith((async () => {
    const cache = await caches.open(CACHE);
    try {
      const res = await fetch(req);
      if (res.ok && res.type === "basic") await cache.put(req, res.clone());
      return res;
    } catch (err) {
      const hit = await cache.match(req, { ignoreSearch: true, ignoreVary: true });
      if (hit) return hit;
      throw err;
    }
  })());
});

// Clic en una notificación: vuelve a la pestaña de FocusTimer.
self.addEventListener("notificationclick", e => {
  e.notification.close();
  e.waitUntil((async () => {
    const tabs = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    if (tabs.length) return tabs[0].focus();
    return self.clients.openWindow("./");
  })());
});
