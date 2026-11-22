import { Toast } from "bootstrap";
import { html, setHtml } from "./html.js";
import { icon } from "./icon.js";

let container;

// Mesaj scurt în colțul din dreapta jos. color: success | warning | danger | primary
export function toast(message, color = "success") {
  if (!container) {
    container = document.createElement("div");
    container.className = "toast-container position-fixed bottom-0 end-0 p-3";
    document.body.append(container);
  }

  const el = document.createElement("div");
  el.className = `toast align-items-center text-bg-${color} border-0`;
  el.setAttribute("role", "status");
  setHtml(el, html`
    <div class="d-flex">
      <div class="toast-body">${message}</div>
      <button type="button" class="btn-close me-2 m-auto" data-bs-dismiss="toast" aria-label="Închide">${icon("x")}</button>
    </div>`);
  container.append(el);
  el.addEventListener("hidden.bs.toast", () => el.remove());
  new Toast(el, { delay: 3500 }).show();
}
