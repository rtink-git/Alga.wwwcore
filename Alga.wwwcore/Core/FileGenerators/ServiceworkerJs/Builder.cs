namespace Alga.wwwcore.Core.FileGenerators.ServiceworkerJs;

sealed class Builder
{
    public void Do(Req req)
    {
        // Deliberately no fetch handler: HTML/API responses must not be cached here.
        // CacheUrls and OfflinePageUrl remain compatibility settings, not active features.
        const string code = """
            self.addEventListener('install', (event) => {
                event.waitUntil(self.skipWaiting());
            });
            self.addEventListener('activate', (event) => {
                event.waitUntil(self.clients.claim());
            });
            """;
        AtomicFile.WriteIfChanged(Path.Combine(req.DirectoryPath, "serviceworker.js"), code);
    }
}
