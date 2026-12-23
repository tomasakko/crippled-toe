// Shows fired price alerts while the web app is closed. The backend sends { title, body, data } (WebPushSender.cs).
const icon = 'icons/Icon-192.png';
const alertsPage = './#/alerts';

self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

self.addEventListener('push', (event) => {
  const { title, body, data } = event.data.json();
  event.waitUntil(self.registration.showNotification(title, { body, icon, tag: data.alertId }));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  event.waitUntil(openApp());
});

async function openApp() {
  const [openWindow] = await self.clients.matchAll({ type: 'window' });
  return openWindow ? openWindow.focus() : self.clients.openWindow(alertsPage);
}
