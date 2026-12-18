import { tr } from "./language";
import {
  PieChart,
  Pie,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  CartesianGrid,
  XAxis,
  YAxis,
  Tooltip,
} from "recharts";
import type { Metrics } from "./api";
export default function Graph({ points }: { points: Metrics["points"] }) {
  return (
    <div style={{ height: 215, marginTop: 16 }}>
      <ResponsiveContainer>
        <LineChart
          data={points.map((p) => ({
            ...p,
            at: new Date(p.at).toLocaleTimeString("en-GB", {
              hour: "2-digit",
              minute: "2-digit",
            }),
          }))}
          margin={{ left: -20, right: 16, top: 8 }}
        >
          <CartesianGrid vertical={false} stroke="#e6e8ef" />
          <XAxis
            dataKey="at"
            tickLine={false}
            axisLine={false}
            minTickGap={24}
            tickMargin={10}
          />
          <YAxis allowDecimals={false} tickLine={false} axisLine={false} />
          <Tooltip />
          <Line
            dataKey="count"
            name={tr("Received", "Recibidos")}
            stroke="#0c4597"
            strokeWidth={2.5}
            dot={false}
            isAnimationActive={false}
          />
          <Line
            dataKey="completed"
            name={tr("Of those, completed", "De ellos, completados")}
            stroke="#2885cf"
            strokeDasharray="6 3"
            strokeWidth={2}
            dot={false}
            isAnimationActive={false}
          />
          <Legend />
        </LineChart>
      </ResponsiveContainer>
    </div>
  );
}

export function Ring({
  data,
  total,
}: {
  data: { value: number; fill: string; name: string }[];
  total: number;
}) {
  return (
    <div className="statusChart" aria-hidden="true">
      <PieChart accessibilityLayer={false} width={160} height={160}>
        <Pie
          data={
            total
              ? data.filter((x) => x.value)
              : [{ value: 1, fill: "#e1e8f0" }]
          }
          dataKey="value"
          innerRadius={53}
          outerRadius={75}
          isAnimationActive={false}
        />
      </PieChart>
      <strong>{total.toLocaleString()}</strong>
    </div>
  );
}
export function Trend({
  points,
  metric,
}: {
  points: Metrics["points"];
  metric: string;
}) {
  return (
    <div className="trend" aria-hidden="true">
      <LineChart
        accessibilityLayer={false}
        width={86}
        height={34}
        data={points}
      >
        <Line
          dataKey={metric}
          stroke="#1263bf"
          strokeWidth={2}
          dot={false}
          isAnimationActive={false}
        />
      </LineChart>
    </div>
  );
}
