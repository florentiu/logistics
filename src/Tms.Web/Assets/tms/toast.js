import { Toast } from "bootstrap";
import { esc } from "./format.js";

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
  el.innerHTML = `
    <div class="d-flex">
      <div class="toast-body">${esc(message)}</div>
      <button type="button" class="btn-close${color === "warning" ? "" : " btn-close-white"} me-2 m-auto" data-bs-dismiss="toast" aria-label="Închide"></button>
    </div>`;
  container.append(el);
  el.addEventListener("hidden.bs.toast", () => el.remove());
  new Toast(el, { delay: 3500 }).show();
}
