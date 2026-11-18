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
import { initNav } from "./nav.js";
import { startNavigator } from "./navigator.js";

initNav();
// Modulele paginilor (<div data-module="nume">) și navigarea fără reîncărcare
startNavigator();
