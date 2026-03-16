# Modbus Protocol Primer

## What is Modbus?

Modbus is a serial communication protocol developed in 1979 by Modicon (now Schneider Electric) for use with PLCs. It has become a de facto standard in industrial environments.

## Key Concepts

### Registers

Modbus organizes data into **registers** — numbered storage locations inside a device.

There are 4 types of data:

| Type | Address Range | Access | Size | Common Use |
|------|-------------|--------|------|------------|
| Coils | 00001–09999 | Read/Write | 1 bit | Digital outputs (on/off) |
| Discrete Inputs | 10001–19999 | Read Only | 1 bit | Digital inputs (switches) |
| Input Registers | 30001–39999 | Read Only | 16 bit | Analog inputs |
| Holding Registers | 40001–49999 | Read/Write | 16 bit | Configuration & data |

In this lab, we use **Holding Registers** (40001+) to store sensor values.

### Addressing

Modbus uses a **1-based** address convention in documentation (40001) but **0-based** in the protocol wire format. So register 40001 = protocol address 0.

### Function Codes

Common Modbus function codes:

| Code | Name | Purpose |
|------|------|---------|
| 0x01 | Read Coils | Read digital outputs |
| 0x02 | Read Discrete Inputs | Read digital inputs |
| 0x03 | Read Holding Registers | Read 16-bit registers |
| 0x04 | Read Input Registers | Read analog inputs |
| 0x06 | Write Single Register | Write one register |
| 0x10 | Write Multiple Registers | Write multiple registers |

This lab uses **Function Code 0x03** — Read Holding Registers.

### Master/Slave Architecture

- **Master (Client)**: Initiates requests — "give me register 40001–40006"
- **Slave (Server)**: Responds with data — "here are the 6 register values"

Only the master can initiate communication. Slaves only respond.

### Modbus TCP

Modbus TCP wraps the Modbus protocol in TCP/IP packets. This is what we use in this lab.

- Default port: **502** (we use 1502 to avoid privileged ports)
- No checksum needed (TCP handles it)
- Adds a 7-byte MBAP header (transaction ID, protocol ID, length, unit ID)

## Data Representation

Registers are 16-bit unsigned integers (0–65535). To represent:

- **Decimals**: Multiply by scaling factor. 25.3°C → store as 253 (×10)
- **Negative values**: Use two's complement
- **32-bit values**: Span two consecutive registers
- **Strings**: Pack characters into register pairs

## Polling Pattern

Industrial systems typically use a **polling** pattern:

```
while (running) {
    1. Send "Read Holding Registers" request
    2. Receive register values
    3. Transform raw values to engineering units
    4. Forward to SCADA/historian/MQTT
    5. Wait for next poll interval
}
```

Key considerations:
- **Persistent connections** — Don't reconnect each poll cycle
- **Batch reads** — Read all registers in one request, not individually
- **Timing** — Typical poll rates: 100ms to 10s depending on application

## This Lab's Architecture

```
Device Simulator (Modbus Slave)
  └── Holding Registers [0..5]
        ├── 0: Temperature (×10)
        ├── 1: Humidity
        ├── 2: Pressure
        ├── 3: Voltage
        ├── 4: Current (×10)
        └── 5: Power

Master Gateway (Modbus Master)
  └── Polls every 1 second
        └── Reads registers 0–5 in single batch
              └── Transforms to TelemetryReading
                    └── Publishes JSON to MQTT
```
