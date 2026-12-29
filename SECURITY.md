# Security Policy

## Supported versions

NetApiFlow is pre-1.0 (`0.x.y`). Security fixes are released against the latest `0.x` version
only. There is no long-term support branch before `1.0.0`.

## Reporting a vulnerability

If you find a security vulnerability in NetApiFlow, please **do not** open a public GitHub issue.

Report it privately through [GitHub's private vulnerability reporting](https://github.com/Douglasproglima/netapiflow/security/advisories/new)
for this repository, or by emailing the maintainer directly (see the GitHub profile
[@Douglasproglima](https://github.com/Douglasproglima) for contact details).

Please include:

- A description of the vulnerability and its potential impact.
- Steps to reproduce it, ideally with a minimal code sample.
- The affected package(s) and version(s).

You should expect an initial response within a few days. Once a fix is confirmed, a new patch
version is released and the advisory is disclosed.

## Scope

NetApiFlow is a diagnostic dashboard for ASP.NET Core applications. It never captures request
bodies, method arguments, headers, query strings, or the values of SQL parameters (see
[docs/adr/0007-nunca-capturar-payload.md](docs/adr/0007-nunca-capturar-payload.md)). The text of a
SQL command is recorded only when `CaptureSqlText` is on, and that option starts off.

One thing can still carry a value: the message of an error. NetApiFlow records that message, and your
code or the database can write a value of the request in it, also with `CaptureSqlText` off. PostgreSQL, for example, answers a
conversion that fails with `invalid input syntax for type integer: "..."`, with the value between the
quotes. A sanitizer removes known shapes, such as passwords, tokens and e-mail addresses, and nothing
more. See [Sensitive data](README.md#sensitive-data).

By default, the dashboard is only reachable in `Development` environments (see
[docs/adr/0006-dashboard-restrito-a-development.md](docs/adr/0006-dashboard-restrito-a-development.md)).
A report that the dashboard can be reached in another environment without explicit configuration is
treated as a security issue.

The MCP server (`NetApiFlow.Mcp`, at `/flow/mcp`) is in scope, with the same rule as the dashboard. A
report that it answers, or serves trace data, outside `Development` without `.RequireAuthorization(...)`
or an `IFlowAccessFilter`, or that it accepts a request with an `Origin` that does not match its `Host`, or,
in `Development`, a `Host` that is neither a loopback name nor declared in `AllowedHosts`, is treated as a
security issue.
