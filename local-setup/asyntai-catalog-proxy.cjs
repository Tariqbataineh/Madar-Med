const http = require('node:http');
const https = require('node:https');
const fs = require('node:fs');
const localCertificate = fs.readFileSync(__dirname + '/asyntai-local-cert.pem');

const feedPaths = new Set(['/asyntai-feed/products', '/asyntai-feed/pages']);
const publicPaths = new Set(['/', '/vital-signs', '/respiratory-care', '/mobility-support', '/first-aid', '/nabd-gifts', '/about-nabd-med', '/nabd-shipping']);
const publicAssets = /^\/(?:images|css|js|lib|Themes)\/(?:[\w.-]+\/)*[\w.-]+\.(?:css|js|png|jpe?g|gif|svg|webp|ico|woff2?|ttf)$/i;

http.createServer((incoming, outgoing) => {
    const rawPath = incoming.url.split('?')[0];
    const method = incoming.method;
    if (rawPath.split('/').some(segment => segment === '.' || segment === '..') ||
        !['GET', 'HEAD'].includes(method) ||
        (!feedPaths.has(rawPath) && !publicPaths.has(rawPath) && !/^\/nabd-(?:00[1-9]|0[1-5][0-9]|060|gift-(?:25|50|100))$/.test(rawPath) && !publicAssets.test(rawPath))) {
        outgoing.writeHead(404).end();
        return;
    }

    const upstream = https.request({
        hostname: 'localhost',
        ca: localCertificate,
        port: 59579,
        path: feedPaths.has(rawPath) ? incoming.url : rawPath,
        method,
        headers: { host: 'localhost:59579' },
        timeout: 15000
    }, response => {
        if (response.statusCode >= 300 && response.statusCode < 400) {
            response.resume();
            outgoing.writeHead(404).end();
            return;
        }
        const headers = { 'x-robots-tag': 'noindex, nofollow', 'x-content-type-options': 'nosniff' };
        for (const name of ['content-type', 'cache-control']) {
            if (response.headers[name]) headers[name] = response.headers[name];
        }
        outgoing.writeHead(response.statusCode, headers);
        response.pipe(outgoing);
    });
    upstream.on('timeout', () => upstream.destroy());
    upstream.on('error', () => {
        if (!outgoing.headersSent) outgoing.writeHead(502);
        outgoing.end();
    });
    outgoing.on('close', () => upstream.destroy());
    upstream.end();
}).listen(5086, '127.0.0.1');

