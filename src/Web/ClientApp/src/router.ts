import { createRouter, createWebHistory } from "vue-router";
import { token } from "./stores/session";
import { pairingDevice } from "./stores/televisions";

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: "/", redirect: "/tvs" },
    {
      path: "/login",
      component: () => import("./pages/LoginPage.vue"),
      meta: { public: true, title: "Вхід" },
    },
    {
      path: "/tvs",
      component: () => import("./pages/TelevisionsPage.vue"),
      meta: { title: "Мої телевізори" },
    },
    {
      path: "/connect",
      component: () => import("./pages/ConnectPage.vue"),
      meta: { title: "Підключити телефон" },
    },
    {
      path: "/add",
      component: () => import("./pages/DiscoveryPage.vue"),
      meta: { title: "Пошук телевізора" },
    },
    {
      path: "/add/manual",
      component: () => import("./pages/ManualPage.vue"),
      meta: { title: "Додати за IP" },
    },
    {
      path: "/pair",
      component: () => import("./pages/PairingPage.vue"),
      meta: { title: "Спарювання" },
      beforeEnter: () => (pairingDevice.value ? true : "/add"),
    },
    {
      path: "/tvs/:id",
      component: () => import("./components/TvLayout.vue"),
      children: [
        { path: "", redirect: (to) => `/tvs/${String(to.params.id)}/remote` },
        {
          path: "remote",
          component: () => import("./pages/RemotePage.vue"),
          meta: { title: "Пульт" },
        },
        {
          path: "apps",
          component: () => import("./pages/AppsPage.vue"),
          meta: { title: "Застосунки" },
        },
        {
          path: "text",
          component: () => import("./pages/TextPage.vue"),
          meta: { title: "Введення тексту" },
        },
        {
          path: "settings",
          component: () => import("./pages/ProfilePage.vue"),
          meta: { title: "Профіль телевізора" },
        },
        {
          path: "volume",
          component: () => import("./pages/VolumePage.vue"),
          meta: { title: "Гучність" },
        },
        {
          path: "power",
          component: () => import("./pages/PowerPage.vue"),
          meta: { title: "Живлення" },
        },
      ],
    },
    {
      path: "/:pathMatch(.*)*",
      component: () => import("./pages/NotFoundPage.vue"),
      meta: { title: "Сторінку не знайдено" },
    },
  ],
  scrollBehavior: () => ({ top: 0 }),
});
router.beforeEach((to) => {
  if (!to.meta.public && !token.value) return "/login";
  if (to.path === "/login" && token.value) return "/tvs";
});
router.afterEach((to) => {
  document.title = `${String(to.meta.title ?? "Пульт")} · Домашній пульт`;
});
