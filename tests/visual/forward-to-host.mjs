// Cu LOGISTICS_VISUAL_HOST (de pildă host.docker.internal, pe Docker Desktop), browserul din
// container ajunge la aplicație și la Keycloak prin localhost, ca pe calculatorul care le rulează:
// porturile lor din containerul Playwright duc la aceleași porturi de pe gazdă. Pe localhost,
// furnizorul trimite înapoi la adresa înregistrată în Keycloak, iar cookie-urile intrării (Secure)
// merg și pe http. Fără variabilă (de pildă cu --network host pe Linux), nu face nimic.

import net from "node:net";

// portul Keycloak din docker-compose.yml
const keycloakPort = 8180;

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
  const servers = await Promise.all([Number(app.port), keycloakPort].map((port) => forward(port, host)));

  return async () => {
    await Promise.all(servers.map((server) => new Promise((resolve) => server.close(resolve))));
  };
}
