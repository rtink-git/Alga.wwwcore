using System.Security.Cryptography;
using System.Text;

namespace Alga.wwwcore.Core.FileGenerators.AppJs;

sealed class Builder
{
    public string Do(Req req)
    {
        var background = JsLiteral.String(req.BackgroundColor ?? "#FFFFFF");
        var workerUrl = JsLiteral.String(req.ServiceWorkerUrl);
        var workerScope = JsLiteral.String(req.ServiceWorkerScope);
        var js = $$"""
            function isRunningInTelegramWebApp() {
                const tg = window.Telegram?.WebApp;
                return !!(tg && typeof tg.initData === 'string' && tg.initData.length > 0);
            }

            window.IS_RUNNING_IN_TELEGRAM_WEBAPP = isRunningInTelegramWebApp();

            if (window.IS_RUNNING_IN_TELEGRAM_WEBAPP) {
                const tg = window.Telegram.WebApp;
                try {
                    tg.ready();
                    tg.setBackgroundColor({{background}});
                    tg.setHeaderColor('bg_color');
                    tg.expand();
                } catch (error) {
                    console.warn('Telegram WebApp setup:', error);
                }

                try {
                    const encoded = tg.initDataUnsafe?.start_param;
                    if (encoded && !sessionStorage.getItem('redirectedOnce')) {
                        const base64 = encoded.replace(/-/g, '+').replace(/_/g, '/');
                        const padded = base64.padEnd(base64.length + (4 - base64.length % 4) % 4, '=');
                        const bytes = Uint8Array.from(atob(padded), c => c.charCodeAt(0));
                        const decodedPath = new TextDecoder('utf-8', { fatal: true }).decode(bytes);
                        const target = new URL(decodedPath, window.location.origin);
                        if (decodedPath.startsWith('/') && !decodedPath.startsWith('//') &&
                            target.origin === window.location.origin && target.protocol === window.location.protocol &&
                            target.href !== window.location.href) {
                            sessionStorage.setItem('redirectedOnce', 'true');
                            window.location.replace(target.href);
                        }
                    }
                } catch (error) {
                    console.warn('Invalid Telegram start parameter:', error);
                }
            }

            window.IS_PWA_MODE = window.matchMedia('(display-mode: standalone)').matches ||
                window.navigator.standalone === true ||
                document.referrer.startsWith('android-app://') ||
                window.IS_RUNNING_IN_TELEGRAM_WEBAPP;

            window.IS_LOCAL_HOST = ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname) ||
                /^127\.\d+\.\d+\.\d+$/.test(window.location.hostname);

            async function registerServiceWorker() {
                if (!('serviceWorker' in navigator) || window.IS_LOCAL_HOST) return;
                try {
                    const scope = {{workerScope}};
                    await navigator.serviceWorker.register({{workerUrl}}, scope ? { scope } : undefined);
                } catch (error) {
                    console.error('Service Worker registration:', error);
                }
            }

            if (document.readyState === 'complete') registerServiceWorker();
            else window.addEventListener('load', registerServiceWorker, { once: true });
            """;
        // Retain the historical URL for existing clients, but new HTML uses an
        // immutable content-versioned bootstrap. Service worker URL stays stable.
        AtomicFile.WriteIfChanged(Path.Combine(req.DirectoryPath, "app.js"), js);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(js)));
        var name = $"app.{hash}.raw.js";
        var path = Path.Combine(req.DirectoryPath, name);
        if (!File.Exists(path)) AtomicFile.WriteText(path, js);
        return name;
    }
}
