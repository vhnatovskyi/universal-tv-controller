import { createApp } from "vue";
import { Quasar, Notify, Dialog } from "quasar";
import uk from "quasar/lang/uk";
import "@quasar/extras/material-icons/material-icons.css";
import iconSet from "quasar/icon-set/material-icons";
import "quasar/src/css/index.sass";
import "./style.css";
import App from "./App.vue";
import { router } from "./router";
import { api } from "./api";
import { token, startSession, browserSession } from "./stores/session";

// Restore the HttpOnly browser session before the first protected navigation.
if (!token.value || token.value === browserSession) {
  try {
    await api("/access/session", { timeoutMs: 5000 });
    startSession(browserSession);
  } catch {
    /* A fresh browser stays on the code entry page. */
  }
}

createApp(App)
  .use(Quasar, {
    plugins: { Notify, Dialog },
    lang: uk,
    iconSet,
    config: {
      dark: true,
      brand: {
        primary: "#b7e6c8",
        secondary: "#20332d",
        positive: "#b7e6c8",
        negative: "#edafa9",
        dark: "#162024",
      },
      notify: {
        position: "top",
        timeout: 3200,
        classes: "remote-toast",
        textColor: "dark",
      },
    },
  })
  .use(router)
  .mount("#app");
