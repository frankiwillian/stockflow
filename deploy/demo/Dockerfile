# The public demonstration (ADR 0016): the Api and the Worker in one container. It reuses the images of the two, so
# nothing is compiled again. Build from the root of the repository:
#   docker compose build api worker
#   docker build -f deploy/demo/Dockerfile -t stockflow-demo .
# The deploy passes the images and the tag of the commit: --build-arg API_IMAGE=... --build-arg WORKER_IMAGE=...
# --build-arg VERSION=...
ARG API_IMAGE=stockflow-api
ARG WORKER_IMAGE=stockflow-worker

FROM ${WORKER_IMAGE} AS worker

# The image of the Api has the runtime of ASP.NET Core, which includes the one of the Worker.
FROM ${API_IMAGE}
COPY --from=worker /app /worker
COPY --chmod=755 deploy/demo/start.sh /usr/local/bin/stockflow-demo
# The Api sends the version in each answer, and the deploy waits for the one that it published.
ARG VERSION=local
ENV StockFlow__Version=$VERSION
ENTRYPOINT ["stockflow-demo"]
