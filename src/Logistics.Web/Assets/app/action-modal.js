import { Modal } from "bootstrap";
import { refs } from "./dom.js";
import { setHtml } from "./html.js";
import { fitEditorViewport } from "./editor-viewport.js";
import { toast } from "./toast.js";
import { visit } from "../navigator.js";

// Pașii unei pagini, cu aceleași reguli peste tot:
//  - fereastra pașilor (Views/Shared/_ActionModal.cshtml): titlul și câmpurile le dă pagina,
//    „Salvează” e blocat cât pleacă cererea și fereastra nu se închide în timpul ăsta, eroarea
//    apare în fereastră, iar la închidere focusul revine pe butonul de unde a pornit;
//  - un pas fără fereastră (step): butonul e blocat cât pleacă cererea, eroarea apare jos.
// După reușită: mesajul, apoi pagina luată din nou de pe server. Dacă pagina nu mai arată ce e
// pe server (outdated), la fel: mesajul și pagina din nou, în loc de o eroare de corectat.

/** Pagina de acum, luată din nou de pe server (doar conținutul, fără reîncărcare). */
export const reload = () => visit(window.location.href);

/**
 * Pagina nu mai arată ce e pe server: 409 (altcineva a lucrat între timp pe aceleași date) sau o
 * cerere rămasă de lămurit (`unanswered`: transportatorul n-a dat un răspuns clar).
 */
export const outdated = (error) => error.status === 409 || Boolean(error.data?.unanswered);

const FIELDS = "input, select, textarea";

/**
 * Fereastra pașilor din `el` (elementul cu data-ref="modal"). Opțiuni: `scrollable` (corpul se
 * derulează și fereastra stă în zona vizibilă, pe tabletă cu tastatura deschisă), `reload` (cum se
 * iau datele din nou; implicit pagina de pe server).
 */
export function actionModal(el, page, { scrollable = false, reload: refresh = reload } = {}) {
  const els = refs(el);
  if (scrollable) {
    el.querySelector(".modal-dialog").classList.add("modal-dialog-scrollable");
    fitEditorViewport(el, page);
  }
  const modal = new Modal(el);
  page.cleanup(() => modal.dispose());

  let current = null; // fereastra deschisă: { onSubmit, focus, from }
  let ready = true; // „Salvează” se poate apăsa (pagina îl poate ține blocat până alegi ceva)
  let sending = false;
  let after = null; // ce urmează după ce fereastra s-a închis de tot

  const update = () => {
    els.modalSubmit.disabled = sending || !ready;
  };
  const hideError = () => {
    els.modalError.hidden = true;
  };

  page.on(el, "shown.bs.modal", () => {
    if (current?.focus) el.querySelector(current.focus)?.focus();
  });
  page.on(el, "hide.bs.modal", (event) => {
    if (sending) event.preventDefault();
  });
  page.on(el, "hidden.bs.modal", () => {
    const from = typeof current?.from === "function" ? current.from() : current?.from;
    current = null;
    focusBack(from);
    const next = after;
    after = null;
    next?.();
  });
  page.on(els.modalForm, "submit", (event) => {
    event.preventDefault();
    if (current?.onSubmit && !els.modalSubmit.disabled) current.onSubmit(new FormData(event.target));
  });
  // o eroare veche dispare când schimbi ceva în fereastră
  page.on(els.modalForm, "input", hideError);
  page.on(els.modalForm, "change", hideError);

  function close(then = null) {
    if (sending || page.disposed) return; // după plecarea de pe pagină, fereastra nu mai există
    after = then;
    modal.hide();
  }

  return {
    /**
     * Deschide fereastra; `body` e un fragment html`…`. `submit`: textul butonului; fără `onSubmit` fereastra doar arată ceva
     * (fără butoane jos). `focus`: ce primește focusul (implicit primul câmp). `from`: butonul de
     * unde a pornit (sau o funcție care îl găsește), care primește focusul la închidere.
     * `ready: false`: „Salvează” blocat până când pagina cheamă ready(true).
     */
    open({ title, body, submit = "Salvează", onSubmit = null, focus = FIELDS, from = null, ready: canSubmit = true }) {
      current = { onSubmit, focus, from };
      els.modalTitle.textContent = title;
      setHtml(els.modalBody, body);
      els.modalFooter.hidden = !onSubmit;
      els.modalSubmit.textContent = submit;
      ready = canSubmit;
      hideError();
      update();
      modal.show();
    },

    /** „Salvează” se poate apăsa sau nu (cât pleacă o cerere, rămâne blocat oricum). */
    ready(value) {
      ready = value;
      update();
    },

    /**
     * Trimite pasul din fereastră. La reușită: `message`, fereastra se închide, apoi datele se
     * iau din nou (fără, cu `{ reload: false }`: pagina s-a actualizat singură). La eroare:
     * mesajul în fereastră; dacă pagina e depășită, mesajul jos, fereastra se închide și datele
     * se iau din nou. Întoarce true dacă pasul a reușit.
     */
    async send(request, message, { reload: again = true } = {}) {
      // „Salvează” blocat pierde focusul (trece pe pagină, unde Escape nu mai închide fereastra):
      // după o eroare, focusul revine unde era
      const focused = el.contains(document.activeElement) ? document.activeElement : els.modalSubmit;
      sending = true;
      hideError();
      update();
      try {
        await request;
        sending = false;
        toast(message, "success");
        close(again ? refresh : null);
        return true;
      } catch (error) {
        sending = false;
        update();
        if (outdated(error)) {
          toast(error.message, "danger");
          close(refresh);
        } else {
          els.modalError.textContent = error.message;
          els.modalError.hidden = false;
          els.modalError.scrollIntoView({ block: "nearest" });
          if (!el.contains(document.activeElement)) (focused.disabled ? el : focused).focus({ preventScroll: true });
        }
        return false;
      }
    },

    /** Închide fereastra (nu cât pleacă o cerere); `then` rulează după ce s-a închis de tot. */
    close,
  };
}

/**
 * Un pas fără fereastră, pornit de `button`: butonul e blocat (cu textul `busy`, dacă e dat) cât
 * pleacă cererea. La reușită: mesajul (text sau funcție de răspuns) și pagina din nou (`again`:
 * funcție de răspuns, dacă pagina se ia din nou doar uneori; altfel butonul merge din nou).
 * La eroare: mesajul jos și butonul merge din nou; dacă pagina e depășită, pagina din nou.
 */
export async function step(button, request, message, { busy = null, again = () => true } = {}) {
  const content = [...button.childNodes]; // ce scrie pe buton, pus la loc după „busy”
  button.disabled = true;
  if (busy) button.textContent = busy;
  try {
    const result = await request;
    toast(typeof message === "function" ? message(result) : message, "success");
    if (again(result)) {
      reload();
      return;
    }
    button.disabled = false;
    if (busy) button.replaceChildren(...content);
  } catch (error) {
    toast(error.message, "danger");
    if (outdated(error)) {
      reload();
      return;
    }
    button.disabled = false;
    if (busy) button.replaceChildren(...content);
  }
}

// Focusul înapoi unde a pornit fereastra. Un element din meniul unui rând nu se mai vede după ce
// meniul s-a închis: focusul merge pe butonul meniului.
function focusBack(target) {
  const el = target?.closest(".dropdown-menu") ? target.closest(".dropdown")?.querySelector('[data-bs-toggle="dropdown"]') : target;
  if (el?.isConnected) el.focus({ preventScroll: true });
}
