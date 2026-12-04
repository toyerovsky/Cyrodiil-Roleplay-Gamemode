import { startPage } from "../shared/start.js";
import App from "./App.vue";
import { createBridge } from "./bridge.js";
import "@fontsource/eb-garamond/latin-400.css";
import "@fontsource/eb-garamond/latin-ext-400.css";
import "./notebook.css";

startPage(App, createBridge, import.meta.env.DEV ? () => import("./pretend.js") : null);
