# Security Policy

## Reporting a vulnerability

Please do not open a public GitHub issue for a security vulnerability.

Use GitHub's private vulnerability reporting feature for this repository. If
that option is unavailable, contact the repository owner privately through
their GitHub profile.

Include the affected PortFlow version, reproduction steps, potential impact,
and any suggested mitigation. Avoid including real USB serial numbers or other
unnecessary hardware identifiers.

## Scope

PortFlow reads device metadata through Windows APIs and stores preferences and
history locally. Reports involving device enumeration, safe eject, startup
registration, local data exposure, or unintended command execution are in
scope.
