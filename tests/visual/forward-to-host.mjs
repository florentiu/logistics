// Cu LOGISTICS_VISUAL_HOST (de pildă host.docker.internal, pe Docker Desktop), browserul din
// container ajunge la aplicația de pe gazdă folosind aceeași adresă localhost ca sesiunea salvată.

import net from "node:net";

function forward(port, host) {
  return new Promise((resolve, reject) => {
    const server = net.createServer((client) => {
      const upstream = net.connect(port, host);
      const close = () => {
        client.destroy();
        upstream.destroy();
      };
      client.on("error", close);
      upstream.on("error", close);
      client.pipe(upstream).pipe(client);
    });
    server.once("error", reject);
    server.listen(port, () => resolve(server));
  });
}

export default async function forwardToHost(config) {
  const host = process.env.LOGISTICS_VISUAL_HOST;
  if (!host) return undefined;

  const app = new URL(config.projects[0].use.baseURL);
  if (app.hostname !== "localhost") throw new Error(`Cu LOGISTICS_VISUAL_HOST, aplicația e la http://localhost:<port> (acum: ${app.origin}).`);
  const server = await forward(Number(app.port), host);

  return () => new Promise((resolve) => server.close(resolve));
}
