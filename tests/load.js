import http from "k6/http";
import { check, sleep } from "k6";
export const options = {
  ...(__ENV.SOAK
    ? {
        scenarios: {
          steady: {
            executor: "constant-arrival-rate",
            rate: 5,
            timeUnit: "1s",
            duration: "2m",
            preAllocatedVUs: 4,
            maxVUs: 8,
          },
        },
      }
    : { vus: 4, iterations: 80 }),
  thresholds: { checks: ["rate==1"], http_req_duration: ["p(95)<1000"] },
};
export default function () {
  const eventId = "load-" + __ENV.RUN + "-" + __VU + "-" + __ITER;
  const event = {
    eventId,
    eventType: "inventory.updated",
    source: "ecommerce",
    priority: __VU === 1 ? "normal" : "high",
    schemaVersion: 1,
    correlationId: eventId,
    occurredAt: new Date().toISOString(),
    payload: { productId: "SKU-01", quantity: 1 },
  };
  const response = http.post(
    "http://127.0.0.1:" + (__ENV.PORT || 5181) + "/api/v1/events",
    JSON.stringify(event),
    {
      headers: {
        "Content-Type": "application/json",
        "X-Api-Key": __ENV.API_KEY,
      },
    },
  );
  check(response, { accepted: (r) => r.status === 202 });
  sleep(0.1);
}
