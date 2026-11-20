// Fonturile (locale, fără internet): IBM Plex Sans + Mono, latin și latin-ext (ă, î, ș, ț)
import "@fontsource/ibm-plex-sans/latin-400.css";
import "@fontsource/ibm-plex-sans/latin-ext-400.css";
import "@fontsource/ibm-plex-sans/latin-500.css";
import "@fontsource/ibm-plex-sans/latin-ext-500.css";
import "@fontsource/ibm-plex-sans/latin-600.css";
import "@fontsource/ibm-plex-sans/latin-ext-600.css";
import "@fontsource/ibm-plex-mono/latin-400.css";
import "@fontsource/ibm-plex-mono/latin-ext-400.css";
import "@fontsource/ibm-plex-mono/latin-500.css";
import "@fontsource/ibm-plex-mono/latin-ext-500.css";
import "./styles/main.scss";
import "bootstrap"; // JS-ul Bootstrap: dropdown, modal, tooltip, toast ...
import { initShell } from "./shell.js";
import { initAttention } from "./attention.js";
import { startNavigator } from "./navigator.js";

// Bara de sus: panoul cu toate paginile, căutarea (Ctrl K), scurtăturile (G apoi litera) și excepțiile
initShell();
initAttention();
// Bara de status (doar în paginile cu layout; pe login nu se încarcă planul)
if (document.getElementById("statusbar")) import("./statusbar.js").then((m) => m.startStatusBar());
// Modulele paginilor (<div data-module="nume">) și navigarea fără reîncărcare
startNavigator();
