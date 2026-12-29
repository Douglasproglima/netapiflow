export const TRACE_EXPORTED_BY_0_8_0 = String.raw`{
  "traceId": "1f518ba967d1e917b8a4ac1e2fb6faae",
  "method": "GET",
  "routeTemplate": "/orders",
  "httpStatus": 200,
  "status": "Success",
  "startedAt": "2026-12-29T00:50:54.247560Z",
  "endedAt": "2026-12-29T00:50:55.304191Z",
  "durationMicros": 1056631,
  "spanCount": 2,
  "truncated": false,
  "errorMessage": null,
  "tags": {
    "w3c.trace_id": "bb30e8f23a1f1c14f26342af46b7be08"
  },
  "spans": [
    {
      "spanId": "b073209e823a8564",
      "parentSpanId": null,
      "sequence": 1,
      "component": "Minimal API",
      "operation": "GET /orders",
      "type": "Endpoint",
      "startedAt": "2026-12-29T00:50:54.534586Z",
      "endedAt": "2026-12-29T00:50:55.303254Z",
      "durationMicros": 768668,
      "status": "Success",
      "errorType": null,
      "errorMessage": null,
      "isErrorOrigin": false,
      "tags": {},
      "logs": []
    },
    {
      "spanId": "f9149d0c43a6412f",
      "parentSpanId": "b073209e823a8564",
      "sequence": 2,
      "component": "EntityFrameworkCore",
      "operation": "SELECT Orders",
      "type": "Database",
      "startedAt": "2026-12-29T00:50:55.264970Z",
      "endedAt": "2026-12-29T00:50:55.269290Z",
      "durationMicros": 4319,
      "status": "Success",
      "errorType": null,
      "errorMessage": null,
      "isErrorOrigin": false,
      "tags": {
        "sql": "SELECT \"o\".\"Id\", \"o\".\"Total\"\r\nFROM \"Orders\" AS \"o\"\r\nWHERE \"o\".\"Total\" > 10"
      },
      "logs": []
    }
  ]
}`;
