// Unele browsere micșorează doar zona vizibilă când apare tastatura virtuală.
export function fitEditorViewport(editor, page) {
  const viewport = window.visualViewport;
  const app = editor.closest(".app");
  if (!viewport || !app) return;

  function clear() {
    app.style.removeProperty("--app-editor-bottom");
    app.style.removeProperty("--app-editor-height");
    app.style.removeProperty("--app-editor-top");
  }

  function sync() {
    if (viewport.scale !== 1 || window.innerHeight - viewport.height < 2) {
      clear();
      return false;
    }

    const top = Math.max(0, viewport.offsetTop);
    const bottom = Math.min(top + viewport.height, window.innerHeight);
    app.style.setProperty("--app-editor-bottom", `${bottom}px`);
    app.style.setProperty("--app-editor-height", `${bottom - top}px`);
    app.style.setProperty("--app-editor-top", `${top}px`);
    return true;
  }

  page.on(viewport, "resize", () => {
    if (!sync()) return;
    const field = document.activeElement;
    if (editor.contains(field) && field.matches("input, textarea")) {
      field.scrollIntoView({ block: "nearest", inline: "nearest" });
    }
  });
  page.on(viewport, "scroll", sync);
  page.cleanup(clear);
  sync();
}
