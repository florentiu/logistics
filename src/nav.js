// Meniul din stânga pe mobil: se deschide cu ☰, se închide cu click în afară sau Esc.
// Linkul activ și titlul paginii vin din PHP (app/Views/partials/sidebar.php).
export function initNav() {
  const sidebar = document.getElementById("sidebar");
  const backdrop = document.getElementById("backdrop");
  const menuBtn = document.getElementById("menuBtn");
  if (!sidebar || !backdrop || !menuBtn) return;

  const openMenu = () => {
    sidebar.classList.add("open");
    backdrop.classList.add("show");
  };
  const closeMenu = () => {
    sidebar.classList.remove("open");
    backdrop.classList.remove("show");
  };

  menuBtn.addEventListener("click", openMenu);
  backdrop.addEventListener("click", closeMenu);
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") closeMenu();
  });
}
