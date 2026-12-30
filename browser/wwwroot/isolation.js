// Cross-origin isolation for hosts that cannot send headers (GitHub Pages).
// The game runs on its own thread, which needs SharedArrayBuffer, which a page only gets when it is served with
// Cross-Origin-Opener-Policy and Cross-Origin-Embedder-Policy. Where the server sends them (such as Caddy), this
// does nothing. Otherwise this same file registers itself as a service worker that serves every file of the site
// again with those headers, and the page loads once more, now isolated.
if (typeof window === 'undefined') {
	// the service worker

	// a file, asked for up to three more times when the server is busy for a moment (GitHub Pages now and then answers 503)
	const fetchAgain = async request => {
		for (let wait = 500; ; wait *= 3) {
			const last = request.method !== 'GET' || wait > 5000;
			try {
				const response = await fetch(request.clone());
				if (last || (response.status < 500 && response.status !== 429))
					return response;
			} catch (error) {
				if (last)
					throw error;
			}
			await new Promise(resolve => setTimeout(resolve, wait));
		}
	};

	self.addEventListener('install', () => self.skipWaiting());
	self.addEventListener('activate', event => event.waitUntil(self.clients.claim()));
	self.addEventListener('fetch', event => {
		const request = event.request;
		if (request.cache === 'only-if-cached' && request.mode !== 'same-origin')
			return;
		event.respondWith(fetchAgain(request).then(response => {
			if (response.status === 0 || new URL(request.url).origin !== self.location.origin)
				return response;
			const headers = new Headers(response.headers);
			headers.set('Cross-Origin-Opener-Policy', 'same-origin');
			headers.set('Cross-Origin-Embedder-Policy', 'require-corp');
			headers.set('Cross-Origin-Resource-Policy', 'same-origin');
			return new Response(response.body, { status: response.status, statusText: response.statusText, headers });
		}));
	});
} else if (!window.crossOriginIsolated && window.isSecureContext && 'serviceWorker' in navigator) {
	// the page: once the worker controls it, a reload is served isolated (only one try, so it never loops)
	const tried = sessionStorage.getItem('openciv1-isolation');
	navigator.serviceWorker.register(document.currentScript.src).then(registration => {
		if (tried)
			return;
		sessionStorage.setItem('openciv1-isolation', '1');
		if (registration.active && navigator.serviceWorker.controller)
			window.location.reload();
		else
			navigator.serviceWorker.addEventListener('controllerchange', () => window.location.reload());
	});
}
