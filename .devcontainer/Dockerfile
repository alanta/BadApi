FROM docker.io/grafana/k6:2.4.0 AS k6

FROM mcr.microsoft.com/devcontainers/dotnet:10.0-noble
# k6 runs the load test of the DDoS lab
COPY --from=k6 /usr/bin/k6 /usr/local/bin/k6
