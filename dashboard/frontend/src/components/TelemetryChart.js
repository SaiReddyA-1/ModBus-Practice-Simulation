import React from "react";
import {
  LineChart,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
} from "recharts";

function CustomTooltip({ active, payload, label, unit, color }) {
  if (!active || !payload || !payload.length) return null;
  return (
    <div className="custom-tooltip">
      <div className="tooltip-time">{label}</div>
      <div className="tooltip-value" style={{ color }}>
        {payload[0].value?.toFixed(1)} {unit}
      </div>
    </div>
  );
}

function TelemetryChart({ title, data, dataKey, color, unit, min, max }) {
  const currentValue =
    data.length > 0 ? data[data.length - 1][dataKey] : null;

  return (
    <div className="chart-card">
      <div className="chart-header">
        <span className="chart-title">{title}</span>
        {currentValue !== null && (
          <span className="chart-current" style={{ color }}>
            {currentValue.toFixed(1)} {unit}
          </span>
        )}
      </div>

      {data.length === 0 ? (
        <div className="chart-no-data">Waiting for data...</div>
      ) : (
        <ResponsiveContainer width="100%" height={220}>
          <LineChart
            data={data}
            margin={{ top: 5, right: 12, left: 0, bottom: 5 }}
          >
            <CartesianGrid
              strokeDasharray="3 3"
              stroke="#e5e7eb"
              vertical={false}
            />
            <XAxis
              dataKey="time"
              tick={{ fill: "#9ca3af", fontSize: 11 }}
              tickLine={false}
              axisLine={{ stroke: "#e5e7eb" }}
              interval="preserveStartEnd"
              minTickGap={40}
            />
            <YAxis
              domain={[min, max]}
              tick={{ fill: "#9ca3af", fontSize: 11 }}
              tickLine={false}
              axisLine={{ stroke: "#e5e7eb" }}
              width={50}
              tickFormatter={(v) => v.toFixed(0)}
            />
            <Tooltip
              content={<CustomTooltip unit={unit} color={color} />}
              cursor={{ stroke: "#d1d5db" }}
            />
            <Line
              type="monotone"
              dataKey={dataKey}
              stroke={color}
              strokeWidth={2}
              dot={false}
              activeDot={{
                r: 5,
                fill: color,
                stroke: "#ffffff",
                strokeWidth: 2,
              }}
              animationDuration={300}
              animationEasing="ease-in-out"
            />
          </LineChart>
        </ResponsiveContainer>
      )}
    </div>
  );
}

export default TelemetryChart;
