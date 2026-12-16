FROM mysql:8.0

# Default database name; can be overridden at runtime
ENV MYSQL_DATABASE=db2d6
ENV MYSQL_ROOT_HOST=%

# Ship schema and seed data inside the image so containers start ready-to-use
COPY database/scripts/ /docker-entrypoint-initdb.d/

# Manual content refresh for existing installs (docs/content-refresh.md).
# Not in docker-entrypoint-initdb.d: it must never run by itself.
COPY database/upgrade/ /upgrade/

EXPOSE 3306
