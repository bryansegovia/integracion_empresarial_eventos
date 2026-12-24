import { translate as tLabel } from "./language";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { request, session, useData, cache } from "./api";
const types = [
  "order.created",
  "order.cancelled",
  "inventory.updated",
  "invoice.requested",
  "shipment.requested",
];
type Config = {
  id: string;
  target: string;
  timeoutMs: number;
  types: string[];
};
type Destination = Config & {
  enabled: boolean;
  completed: number;
  failed: number;
};
function Editor({ item, close }: { item: Config | null; close: () => void }) {
  const {
    register,
    handleSubmit,
    formState: { isSubmitting },
  } = useForm<Config>({
    defaultValues: item ?? {
      id: "",
      target: "Inventory",
      timeoutMs: 6000,
      types: [],
    },
  });
  const [error, setError] = useState("");
  return (
    <section>
      <h2>{item ? tLabel("Edit integration") : tLabel("New integration")}</h2>
      <form
        onSubmit={handleSubmit(async (data) => {
          if (!data.types?.length) {
            setError(tLabel("Select at least one event type."));
            return;
          }
          try {
            await request(
              item ? `integrations/${item.id}` : "integrations",
              {
                id: data.id,
                target: item?.target ?? data.target,
                timeoutMs: data.timeoutMs,
                types: data.types,
              },
              item ? "PUT" : "POST",
            );
            await cache.invalidateQueries();
            close();
          } catch (e) {
            setError((e as Error).message);
          }
        })}
      >
        <div className="filters mt-4">
          <label>
            {tLabel("Name")}
            <input
              required
              readOnly={!!item}
              pattern="[A-Za-z0-9\\-]{2,40}"
              {...register("id")}
            />
          </label>
          <label>
            {tLabel("Service")}
            <select disabled={!!item} {...register("target")}>
              {["Inventory", "Billing", "Logistics"].map((t) => (
                <option key={t}>{t}</option>
              ))}
            </select>
          </label>
          <label>
            {tLabel("Timeout (ms)")}
            <input
              required
              type="number"
              min={250}
              max={6000}
              {...register("timeoutMs", { valueAsNumber: true })}
            />
          </label>
        </div>
        <fieldset className="mt-5">
          <legend>{tLabel("Subscribed events")}</legend>
          <div className="filters mt-3">
            {types.map((t) => (
              <label key={t} className="subscription">
                <input type="checkbox" value={t} {...register("types")} />
                {t}
              </label>
            ))}
          </div>
        </fieldset>
        {error && <p role="alert">{error}</p>}
        <div className="filters mt-5">
          <button type="submit" disabled={isSubmitting}>
            {tLabel("Save integration")}
          </button>
          <button className="menu" type="button" onClick={close}>
            {tLabel("Cancel")}
          </button>
        </div>
      </form>
    </section>
  );
}
export default function Integrations() {
  const { data, isError } = useData<Destination[]>("integrations");
  const [current, set] = useState<Config | null | undefined>();
  const [notice, report] = useState<{ id: string; text: string }>();
  const admin = session?.role === "Administrator";
  async function act(item: Destination, probe: boolean) {
    try {
      if (probe) {
        await request(`integrations/${item.id}/test`, {});
        report({ id: item.id, text: tLabel("Connection successful") });
        return;
      }
      const { default: Swal } = await import("sweetalert2");
      if (
        !(
          await Swal.fire({
            titleText: `${(item.enabled ? `${tLabel("Pause")} ` : `${tLabel("Enable")} `) + item.id}?`,
            text: item.enabled
              ? tLabel(
                  "Deliveries will retry and may reach dead letter while paused.",
                )
              : tLabel("Future deliveries will resume."),
            showCancelButton: true,
            cancelButtonText: tLabel("Cancel"),
            focusCancel: true,
            confirmButtonText: item.enabled
              ? tLabel("Pause")
              : tLabel("Enable"),
            confirmButtonColor: item.enabled ? "#b22a42" : "#0c4597",
          })
        ).isConfirmed
      )
        return;
      await request(`integrations/${item.id}/status`, !item.enabled, "PATCH");
      report(undefined);
      await cache.invalidateQueries();
    } catch (e) {
      report({ id: item.id, text: (e as Error).message });
    }
  }
  if (!data)
    return (
      <p role="status">
        {isError
          ? tLabel("Unable to load integrations. Retrying…")
          : tLabel("Loading…")}
      </p>
    );
  if (current !== undefined)
    return <Editor item={current} close={() => set(undefined)} />;
  return (
    <>
      <div className="row">
        <h2>{tLabel("Service destinations")}</h2>
        {admin && (
          <button type="button" onClick={() => set(null)}>
            {tLabel("New integration")}
          </button>
        )}
      </div>
      {data.map((item) => (
        <section key={item.id} className="integration-destination">
          <div className="row">
            <h2>{item.id}</h2>
            <span className={item.enabled ? "badge Enabled" : "badge"}>
              {item.enabled ? tLabel("Enabled") : tLabel("Paused")}
            </span>
          </div>
          <dl className="integration-facts">
            <div>
              <dt>{tLabel("Service")}</dt>
              <dd>{item.target}</dd>
            </div>
            <div>
              <dt>{tLabel("Timeout (ms)")}</dt>
              <dd>{item.timeoutMs}</dd>
            </div>
            <div>
              <dt>{tLabel("Completed")}</dt>
              <dd>{item.completed}</dd>
            </div>
            <div>
              <dt>{tLabel("Dead letter")}</dt>
              <dd>{item.failed}</dd>
            </div>
          </dl>
          <div className="flex flex-wrap gap-2 my-4">
            {item.types.map((t) => (
              <code key={t} className="bg-slate-100 p-1 rounded">
                {t}
              </code>
            ))}
          </div>
          {admin && (
            <div className="filters">
              <button type="button" className="menu" onClick={() => set(item)}>
                {tLabel("Edit")}
              </button>
              <button
                type="button"
                className="menu"
                onClick={() => act(item, true)}
              >
                {tLabel("Test connection")}
              </button>
              <button
                type="button"
                className={item.enabled ? "danger" : ""}
                onClick={() => act(item, false)}
              >
                {item.enabled ? tLabel("Pause") : tLabel("Enable")}
              </button>
              {notice?.id === item.id && (
                <span role="status">{notice.text}</span>
              )}
            </div>
          )}
        </section>
      ))}
    </>
  );
}
