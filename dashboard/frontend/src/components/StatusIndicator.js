import React from "react";

function StatusIndicator({ connected }) {
  const status = connected ? "connected" : "disconnected";
  const label = connected ? "Connected" : "Disconnected";

  return (
    <div className={`status-indicator ${status}`}>
      <span className={`status-dot ${status}`} />
      <span>{label}</span>
    </div>
  );
}

export default StatusIndicator;
