import "bootstrap"; // JS-ul Bootstrap: dropdown, modal, tooltip, toast ...
import { initShell } from "./shell.js";
import { initAttention } from "./attention.js";
import { startNavigator } from "./navigator.js";
import "./app/date-field.js"; // <date-field>: câmpul de dată, pe toate paginile (înaintea modulelor paginilor)
import "./app/time-field.js"; // <time-field>: câmpul de oră (Setări)

// Bara de sus: panoul cu toate paginile, căutarea (Ctrl K), scurtăturile (G apoi litera) și excepțiile
initShell();
initAttention();
// Bara de status (doar în paginile cu layout; pe login nu se încarcă planul)
if (document.getElementById("statusbar")) import("./statusbar.js").then((m) => m.startStatusBar());
// Modulele paginilor (<div data-module="nume">) și navigarea fără reîncărcare
startNavigator();
