import { useCallback } from "react";
import { translate as tLabel } from "./language";
import { tr, Language } from "./language";
import { useLocation } from "react-router-dom";
import { useState, useEffect } from "react";
import { useNavigate } from "react-router-dom";
import { useForm } from "react-hook-form";
import { request, setSession, type Session, cache } from "./api";
import mark from "./art/wordmark.webp";
import first from "./art/scene0.webp";
import second from "./art/scene1.webp";
import third from "./art/scene2.webp";
const slides = [
  [
    first,
    "One order, three destinations.",
    "Route events to inventory, billing and logistics from a single request.",
  ],
  [
    second,
    "Every delivery in view.",
    "Follow each event through the queue and inspect its delivery history.",
  ],
  [
    third,
    "Recover missed deliveries.",
    "Retry only the steps that failed while preserving successful operations.",
  ],
];
export function Login() {
  const go = useNavigate();
  const [slide, set] = useState(0);
  const [playing, play] = useState(
    !matchMedia("(prefers-reduced-motion: reduce)").matches,
  );
  const [busy, wait] = useState(false);
  const [error, report] = useState("");
  const { register, handleSubmit } = useForm<{
    username: string;
    password: string;
  }>();
  useEffect(() => {
    if (!playing) return;
    const timer = setInterval(() => set((i) => (i + 1) % slides.length), 7200);
    return () => clearInterval(timer);
  }, [playing]);
  async function enter(data?: { username: string; password: string }) {
    wait(true);
    report("");
    try {
      const user = await request<Session>(
        data ? "auth/login" : "auth/guest",
        data ?? {},
      );
      go("/", { replace: true });
      setSession(user);
    } catch (e) {
      report((e as Error).message);
    } finally {
      wait(false);
    }
  }
  const [image, title, caption] = slides[slide];
  return (
    <div className="access">
      <div className="showcase">
        <img key={image} src={image} alt="" />
        <div className="story">
          <h2>{tLabel(title)}</h2>
          <p>{tLabel(caption)}</p>
          <fieldset
            className="pagination"
            aria-label={tr("Choose image", "Elegir imagen")}
          >
            {slides.map(([, label], index) => (
              <button
                key={label}
                type="button"
                aria-label={tLabel(label)}
                aria-current={slide === index ? "true" : undefined}
                onClick={() => set(index)}
              >
                <span />
              </button>
            ))}
          </fieldset>
          <button
            className="carouselPlayback"
            type="button"
            onClick={() => play(!playing)}
          >
            {playing
              ? tr("Pause images", "Pausar imágenes")
              : tr("Play images", "Reproducir imágenes")}
          </button>
        </div>
      </div>
      <div className="accessPanel">
        <div>
          <Language />
          <img className="wordmark" src={mark} alt="NeivoFlow" />
          <h1>{tLabel("Console sign-in")}</h1>
          <form onSubmit={handleSubmit((input) => enter(input))}>
            <label>
              {tLabel("Username")}
              <input
                autoComplete="username"
                required
                {...register("username")}
              />
            </label>
            <label>
              {tLabel("Password")}
              <input
                type="password"
                autoComplete="current-password"
                required
                {...register("password")}
              />
            </label>
            <button type="submit" disabled={busy}>
              {tLabel("Sign in")}
            </button>
          </form>
          {error && <p role="alert">{error}</p>}
          <div className="guestEntry">
            <h2>{tLabel("Try the console")}</h2>
            <p>
              {tr(
                "Explore for 20 minutes with guided simulations. One visit per network, with a 24-hour cooldown.",
                "Explora durante 20 minutos con simulaciones guiadas. Una visita por red con 24 horas de espera.",
              )}
            </p>
            <button type="button" disabled={busy} onClick={() => enter()}>
              {tLabel("Explore as guest")}
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
export function Timer({ expires }: { expires: string }) {
  const [now, tick] = useState(Date.now());
  const remaining = Math.ceil((Date.parse(expires) - now) / 1000);
  useEffect(() => {
    const t = setInterval(() => tick(Date.now()), 1000);
    return () => clearInterval(t);
  }, []);
  useEffect(() => {
    if (remaining <= 0) setSession();
  }, [remaining]);
  return (
    <div className="timer" title={tLabel("Guest access lasts 20 minutes")}>
      {tr("Guest", "Invitado")} {Math.floor(remaining / 60)}:
      {String(remaining % 60).padStart(2, "0")}
      <small>{tLabel("20-minute session")}</small>
    </div>
  );
}
export function Guide({ visit }: { visit: string }) {
  const key = `guide-${visit}`;
  const [step, set] = useState(Number(sessionStorage.getItem(key) ?? 0));
  const [error, report] = useState("");
  const [busy, wait] = useState(false);
  const go = useNavigate();
  const advance = useCallback(
    (n: number) => {
      sessionStorage.setItem(key, String(n));
      set(n);
    },
    [key],
  );
  const { pathname } = useLocation();
  const [position, place] = useState({ top: 96, left: 16 });
  useEffect(() => {
    if (step > 5) return;
    const selector =
      pathname === "/events" && step === 3
        ? "#event-filter"
        : [
            ".kpis",
            ".stats [data-stat=Completed]",
            ".stats [data-stat=Duplicates]",
            "#event-filter",
            "table",
            "table",
          ][step];
    let positioned = false;
    function align() {
      const target = document.querySelector(selector);
      if (target && !positioned && (step === 1 || step === 2)) {
        positioned = true;
        target.scrollIntoView({ block: "center" });
      }
      const rect = target?.getBoundingClientRect();
      const box = document.querySelector(".guide")?.getBoundingClientRect();
      if (!box) return;
      const below = (rect?.bottom ?? 100) + 12;
      const above = (rect?.top ?? 0) - box.height - 12;
      const best =
        below + box.height > innerHeight && above > 65 ? above : below;
      place({
        top: Math.max(65, Math.min(best, innerHeight - box.height - 12)),
        left: Math.max(
          10,
          Math.min(rect?.left ?? 16, innerWidth - box.width - 12),
        ),
      });
    }
    const observer = new ResizeObserver(align);
    const main = document.querySelector("main");
    if (main) observer.observe(main);
    window.addEventListener("resize", align);
    window.addEventListener("scroll", align, true);
    const filter = document.querySelector("#event-filter");
    if (step === 3) (filter as HTMLElement | null)?.focus();
    function selected(e: Event) {
      if ((e.target as HTMLSelectElement).value === "invoice.requested")
        advance(4);
    }
    if (step === 3) filter?.addEventListener("change", selected);
    align();
    return () => {
      observer.disconnect();
      window.removeEventListener("resize", align);
      window.removeEventListener("scroll", align, true);
      filter?.removeEventListener("change", selected);
    };
  }, [step, advance, pathname]);
  async function run() {
    wait(true);
    report("");
    try {
      const result = await request<{ id: string }>("simulations", {
        scenario: ["Normal", "Duplicate", "Permanent"][step],
        count: step === 2 ? 1 : 2,
        eventType: step === 2 ? "invoice.requested" : "order.created",
        rate: 4,
      });
      go(step === 2 ? "/events" : `/sandbox/${result.id}`);
      advance(step + 1);
      window.scrollTo(0, 0);
      await cache.invalidateQueries();
    } catch (e) {
      report((e as Error).message);
    } finally {
      wait(false);
    }
  }
  const steps = [
    [
      tr("Follow an order", "Sigue un pedido"),
      tr(
        "Send two orders. Watch their status change as inventory, billing and logistics process them.",
        "Envía dos pedidos y observa cómo cambia su estado al pasar por inventario, facturación y logística.",
      ),
      tr("Run sample order", "Enviar pedidos"),
    ],
    [
      tr("Detect duplicates", "Detecta duplicados"),
      tr(
        "Check Completed. Now send each order twice and compare Requests with Accepted.",
        "Revisa los completados. Envía cada pedido dos veces y compara solicitudes con aceptados.",
      ),
      tr("Test duplicates", "Probar duplicados"),
    ],
    [
      tr("Simulate a rejection", "Simula un rechazo"),
      tr(
        "Duplicates do not trigger extra deliveries. Now Billing will reject one invoice with HTTP 422, sending it to Dead Letter.",
        "Los duplicados no generan entregas adicionales. Ahora Facturación rechazará una factura con HTTP 422 y pasará a entregas fallidas.",
      ),
      tr("Send failed invoice", "Enviar factura fallida"),
    ],
    [
      tr("Filter events", "Filtra los eventos"),
      tr(
        "Select Billing / Invoice request instead of order.created in the event type filter. Keep all priorities.",
        "En tipo de evento selecciona Facturación / Solicitud de factura en lugar de order.created. Mantén todas las prioridades.",
      ),
      " ",
    ],
    [
      tr("Find the failure", "Localiza el fallo"),
      tr(
        "Only invoices remain. Wait for Dead letter, then open the failed deliveries list.",
        "Solo quedan facturas. Espera el estado Fallido y abre las entregas fallidas.",
      ),
      tr("Inspect dead letter", "Ver entregas fallidas"),
    ],
    [
      tr("Explore with limited access", "Explora con acceso limitado"),
      tr(
        "Open the event ID to inspect delivery attempts. You can explore your results until the session ends.",
        "Abre el ID del evento para revisar los intentos. Puedes explorar tus resultados hasta que termine la sesión.",
      ),
      tr("Finish", "Finalizar"),
    ],
  ];
  if (!steps[step]) return null;
  const [title, body, action] = steps[step];
  return (
    <section
      className="guide"
      data-step={step}
      role="dialog"
      aria-label={title}
      style={position}
    >
      <h2>{tLabel(title)}</h2>
      <p>{body}</p>
      {error && <p role="alert">{error}</p>}
      <div className="filters">
        {step !== 3 && (
          <button
            type="button"
            disabled={busy}
            onClick={() => {
              if (step < 3) void run();
              else {
                if (step === 4) go("/dead-letter");
                advance(step + 1);
              }
            }}
          >
            {action}
          </button>
        )}
        {step === 3 && pathname !== "/events" && (
          <button type="button" onClick={() => go("/events")}>
            {tr("Events", "Eventos")}
          </button>
        )}
        {step < 5 && (
          <button
            type="button"
            className="menu"
            disabled={busy}
            onClick={() => advance(6)}
          >
            {tr("Skip tour", "Omitir guía")}
          </button>
        )}
      </div>
    </section>
  );
}
