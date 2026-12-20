import { mount } from "svelte";
import App from "./App.svelte";
import "./app.css";
// Evaluated at startup so ?debug=1 / ?debug=0 works on any page, before routing.
import "./Shared/debug";

export default mount(App, { target: document.getElementById("app")! });
