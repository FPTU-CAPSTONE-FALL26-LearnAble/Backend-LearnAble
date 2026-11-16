# Monitoring API for the dashboard

`GET /api/v1/monitoring` requires a current JWT with the existing SystemAdministration policy (Admin and Super Admin claim). The response uses `ApiResponse<T>`. Poll every 15–30 seconds; HTTP 200 means the snapshot was retrieved, while `data.status` describes system health.

Example `data`:

```json
{
  "timestamp": "2026-10-29T10:00:00Z",
  "status": "healthy",
  "databaseStatus": "healthy",
  "uptimeSeconds": 3600,
  "workingSetBytes": 125829120,
  "metrics": {
    "windowSeconds": 300,
    "requests": 100,
    "serverErrors": 0,
    "errorRatePercent": 0,
    "averageDurationMs": 42
  },
  "alerts": []
}
```

Display status, database connectivity, uptime, process memory, request count, HTTP 5xx rate and average duration as cards. Render alerts by stable `code`: `database_unavailable` (critical), `high_error_rate` and `high_latency` (warning). Status is unhealthy for database failure, degraded for traffic alerts, otherwise healthy. An empty window has zero request metrics. Database checks have a three-second cancellation timeout and never return internal error details.

Configuration via environment variables or the Monitoring configuration section:

| Environment variable | Default | Meaning |
| --- | --- | --- |
| `Monitoring__MinimumRequests` | 20 | Minimum completed requests before traffic alerts |
| `Monitoring__ErrorRatePercent` | 5 | Alert when HTTP 5xx percentage is at least this value |
| `Monitoring__AverageDurationMs` | 1000 | Alert when average duration is at least this value |

Thresholds must be positive; error percentage must be at most 100. Invalid configuration prevents startup.

`GET /health` remains an anonymous liveness probe for deployment smoke tests. `GET /health/ready` is anonymous and returns only status/timestamp: 200 when database connectivity succeeds, 503 otherwise. Use readiness for routing traffic, liveness for detecting a stopped application.

Metrics use 300 fixed per-second buckets, stored in memory per process. They reset on restart and are not aggregated across replicas. Requests are recorded on completion, including authentication failures and unhandled exceptions (counted as 500). Duration covers the middleware pipeline, including authentication. Health and dashboard polling are excluded. No paths, request bodies, tokens or user identifiers are stored. Process memory is not host/container memory; uptime starts when the metrics collector is initialized.

Alerts are evaluated when the dashboard is polled and clear automatically when conditions resolve. There is no persistent incident history, background notification delivery, Prometheus export or cross-instance aggregation. For historical charts, the dashboard can collect snapshots; durable collection and external notification channels require a separately configured monitoring system. The application cannot report its own complete outage; an external uptime checker must call readiness/liveness to detect that case.
