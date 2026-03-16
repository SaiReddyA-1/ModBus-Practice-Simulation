import React from "react";

function CurrentValue({ label, value, unit, color }) {
  return (
    <div className="current-value-card">
      <div className="current-value-label">{label}</div>
      {value !== null && value !== undefined ? (
        <div className="current-value-number" style={{ color }}>
          {typeof value === "number" ? value.toFixed(1) : value}
          <span className="current-value-unit">{unit}</span>
        </div>
      ) : (
        <div className="current-value-placeholder">--</div>
      )}
    </div>
  );
}

export default CurrentValue;
