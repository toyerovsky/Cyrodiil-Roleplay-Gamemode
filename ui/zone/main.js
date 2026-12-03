import { startPage } from "../shared/start.js";
import App from "./App.vue";
import { createBridge } from "./bridge.js";
import "../shared/click-through.css";
import "./zone.css";
// The font's licence ships beside the font.
import "./fonts/kingthingsEULA.txt?url";

startPage(App, createBridge, import.meta.env.DEV ? () => import("./pretend.js") : null);
