# Refresh the game content of an existing install

MySQL loads the game content (rooms, creatures, weapons and so on) only when it creates a new database. After an upgrade, an existing install has the new app and the **old content** until you run this procedure. A new install does not need it.

## When you need it

Run it when the notes of a release say so. A release that changes `database/scripts/2-data.sql`, a CSV file or a content table must say that.

| Your database was created (or last refreshed) by | Refresh needed |
| --- | --- |
| v0.5.2 or older | Yes. Content and content columns changed in v0.5.3. |
| v0.5.3 to v0.7.0 | No. These releases have the same schema and data scripts. |

If you are not sure, run it: running the procedure when it is not needed does no harm to your saves.

**Known limit for installs from v0.5.2 or older:** adventurers and adventures saved with armour by those versions do not open in v0.5.3 or newer, because the app changed how it stores them. The refresh keeps these saves exactly as they are; it neither causes nor repairs this.

## What it does

- Drops the eight content tables (`meta_table`, `armour_pieces`, `magic_potions`, `magic_scrolls`, `rooms`, `weapons`, `weapon_manoeuvres`, `creatures`), then recreates and loads them. You can run it as many times as you like.
- Does **not** touch your saves, the `adventurers` and `adventures` tables. It also does not change their columns.
- Discards any change you made by hand to a content table.

Three files, always all three and always in this order:

1. `database/upgrade/refresh-content.sql`
2. `database/scripts/1-schema.sql`
3. `database/scripts/2-data.sql`

Never run `2-data.sql` alone on a loaded database: it adds second copies of the rows and then stops with a duplicate key error. If that happened, run the whole procedure; it repairs the content.

Keep the web app and the Data API (DAB) stopped from before the backup until the third file has finished.

## Published images (players)

For an install made with the `docker-compose.yml` and `.env` files from the [README](../README.md#for-players-no-coding-experience-needed). Run the commands in your game folder. They work in PowerShell and in a POSIX shell, and they read the database password inside the container, so you never type it.

1. **Stop the web app and DAB**, and make sure the database is running.

   ```sh
   docker compose stop webapp dab
   docker compose up -d --wait database
   ```

2. **Back up.** The last line of the file must start with `-- Dump completed`. If it does not, stop here.

   ```sh
   docker compose exec -T database sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqldump -uroot --single-transaction --set-gtid-purged=OFF --result-file=/tmp/db2d6-backup.sql --databases db2d6'
   docker compose cp database:/tmp/db2d6-backup.sql db2d6-backup.sql
   ```

3. **Get the new images** and recreate the database container on the same data volume. If your `.env` file pins a version in `IMAGE_TAG`, change it to the new version first.

   ```sh
   docker compose pull
   docker compose up -d --wait database
   ```

4. **Refresh the content.** Wait for `Content refreshed`.

   ```sh
   docker compose exec -T database sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD; export MYSQL_PWD; mysql -uroot < /upgrade/refresh-content.sql && mysql -uroot < /docker-entrypoint-initdb.d/1-schema.sql && mysql -uroot < /docker-entrypoint-initdb.d/2-data.sql && echo Content refreshed'
   ```

   If it says that `/upgrade/refresh-content.sql` does not exist, the database image is older than this procedure and nothing was changed. Check `IMAGE_TAG` and repeat step 3.

5. **Restart** the game.

   ```sh
   docker compose up -d
   ```

6. **Check the [row counts](#expected-row-counts)**, then open the game and load one of your saves.

   ```sh
   docker compose exec -T database sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot -t < /upgrade/row-counts.sql'
   ```

Never add `-v` to `docker compose down`: it deletes the volume that holds your saves.

## Docker Compose from a checkout

For an install started with `src/docker-compose.yml`. Update your checkout, then run the commands from `src/`. The database service is called `mysql` here.

1. **Stop the web app and DAB**, and make sure the database is running.

   ```sh
   docker compose stop webapp dab
   docker compose up -d --wait mysql
   ```

2. **Back up.** The last line of the file must start with `-- Dump completed`.

   ```sh
   docker compose exec -T mysql sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqldump -uroot --single-transaction --set-gtid-purged=OFF --result-file=/tmp/db2d6-backup.sql --databases db2d6'
   docker compose cp mysql:/tmp/db2d6-backup.sql db2d6-backup.sql
   ```

3. **Refresh the content.** This checkout does not use the database image of this project, so first copy the upgrade files into the container. `1-schema.sql` and `2-data.sql` come from your checkout, which is already mounted in the container.

   ```sh
   docker compose cp ../database/upgrade/. mysql:/upgrade
   docker compose exec -T mysql sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD; export MYSQL_PWD; mysql -uroot < /upgrade/refresh-content.sql && mysql -uroot < /docker-entrypoint-initdb.d/1-schema.sql && mysql -uroot < /docker-entrypoint-initdb.d/2-data.sql && echo Content refreshed'
   ```

4. **Rebuild and restart.**

   ```sh
   docker compose up -d --build
   ```

5. **Check the [row counts](#expected-row-counts).**

   ```sh
   docker compose exec -T mysql sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot -t < /upgrade/row-counts.sql'
   ```

## .NET Aspire (AppHost)

The AppHost keeps its MySQL container between runs, and it does **not** reload content when the scripts change. The container also keeps the **old copies** of the scripts it was created with, so copy all three files from your updated checkout.

Your saves live only in that container. Back up **before** you update the checkout: if a later version of the AppHost creates a new MySQL container, it starts without your saves. This happens when you upgrade from v0.5.2, because the AppHost uses a newer MySQL image.

Run the commands from the root of the repository, with Docker. Replace `SQL_CONTAINER` with the name from the first command, such as `sqlsvr2d6-1a2b3c4d`.

1. **Stop the AppHost** (Ctrl+C or stop debugging). This stops the web app and DAB; the MySQL container keeps running. Find it, and start it if Docker was restarted:

   ```sh
   docker ps -a --filter name=sqlsvr2d6 --format '{{.Names}}'
   docker start SQL_CONTAINER
   docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqladmin -uroot --wait=30 ping'
   ```

2. **Back up.** The last line of the file must start with `-- Dump completed`.

   ```sh
   docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqldump -uroot --single-transaction --set-gtid-purged=OFF --result-file=/tmp/db2d6-backup.sql --databases db2d6'
   docker cp SQL_CONTAINER:/tmp/db2d6-backup.sql db2d6-backup.sql
   ```

3. **Update your checkout**, then **refresh the content.** Wait for `Content refreshed`.

   ```sh
   docker cp database/upgrade/. SQL_CONTAINER:/upgrade
   docker cp database/scripts/. SQL_CONTAINER:/upgrade
   docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD; export MYSQL_PWD; mysql -uroot < /upgrade/refresh-content.sql && mysql -uroot < /upgrade/1-schema.sql && mysql -uroot < /upgrade/2-data.sql && echo Content refreshed'
   ```

4. **Start the AppHost** again. If your saves are gone, it created a new MySQL container: [restore the backup](#restore-the-backup).

5. **Check the [row counts](#expected-row-counts).**

   ```sh
   docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot -t < /upgrade/row-counts.sql'
   ```

## Azure

> **Not verified.** Nobody has run these steps on Azure. They come from reading the deployment files in `src/AppHost/infra/` and `src/infra/`.

> **Your saves may not survive a restart on Azure.** The `sqlsvr2d6` container app in those files has no volume for the database files. A restart, a new revision or a redeployment can therefore start an empty database. Back up before you deploy anything.

The apps are `webapp`, `dab` and `sqlsvr2d6`, in the resource group `rg-<your environment name>`. MySQL is reachable only inside the Container Apps environment.

1. **Stop the web app and DAB**: for each of `webapp` and `dab`, find the active revision with `az containerapp revision list` and run `az containerapp revision deactivate`.
2. **Back up.** Open a shell in the database app, then create the backup there. Copy the file somewhere outside the container before you go on. `/docker-entrypoint-initdb.d` is a mounted file share: if you copy the backup there, do not name it `.sql`, `.sql.gz` or `.sh`, and download it from the share.

   ```sh
   az containerapp exec --name sqlsvr2d6 --resource-group RESOURCE_GROUP --command bash
   export MYSQL_PWD=$MYSQL_ROOT_PASSWORD
   mysqldump -uroot --single-transaction --set-gtid-purged=OFF --result-file=/tmp/db2d6-backup.sql --databases db2d6
   ```

3. **Update the scripts.** Upload the new `database/scripts/1-schema.sql` and `2-data.sql` to the file share mounted at `/docker-entrypoint-initdb.d` (`az storage file upload`). **Never put `refresh-content.sql` in that share**: MySQL would run it by itself.
4. **Refresh the content.** In that shell, start `mysql -uroot`, paste the statement from `database/upgrade/refresh-content.sql`, leave `mysql`, then load the two scripts in order:

   ```sh
   mysql -uroot < /docker-entrypoint-initdb.d/1-schema.sql && mysql -uroot < /docker-entrypoint-initdb.d/2-data.sql && echo Content refreshed
   ```

5. **Restart** with `az containerapp revision activate` for `dab` and then `webapp`.
6. **Check the [row counts](#expected-row-counts)** by pasting the query from `database/upgrade/row-counts.sql` into `mysql -uroot`.

On any other MySQL server, the procedure is the same: stop the web app and DAB, back up, run the three files in order with the `mysql` client, restart, check the row counts.

## Expected row counts

For the content of this version:

| table_name | row_count |
| --- | --- |
| meta_table | 53 |
| armour_pieces | 27 |
| magic_potions | 22 |
| magic_scrolls | 18 |
| rooms | 58 |
| weapons | 3 |
| weapon_manoeuvres | 72 |
| creatures | 28 |

`adventurers` and `adventures` are your saves: their counts must be what they were before the refresh.

Counts alone do not prove that the content is current, because a release can change values without adding rows. When a release says the refresh is required, run it.

## If the refresh fails or is interrupted

A run succeeded only if it printed `Content refreshed`. If not, your saves are still intact but the content is not: tables can be missing, empty or half filled until a run finishes. Leave the web app and DAB stopped. (With a content table missing, DAB cannot start at all.)

The commands below are for the published images. In a checkout, use `mysql` instead of `database`. With Aspire, use `docker exec SQL_CONTAINER` instead of `docker compose exec -T database`, and `docker start SQL_CONTAINER` to start the database.

1. Read the error. Start the database again if it stopped (`docker compose up -d --wait database`, or `mysql` in a checkout).
2. If you closed the terminal or pressed Ctrl+C, the refresh can still be running inside the container. Never run two at once. This lists what MySQL is doing; wait until the only line with `Query` in the Command column is `show processlist`:

   ```sh
   docker compose exec -T database sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqladmin -uroot processlist'
   ```

3. Run the refresh step again from the start. It begins by dropping the content tables, so it does not matter where the last run stopped.
4. Continue with the restart and the row counts.

### Restore the backup

Only needed if your saves are lost or something else went wrong; a failed refresh only needs to be run again. Restoring puts back the whole database as it was at the backup: the content of that time, and **without any save made after it**.

**After every restore, refresh the content again before you play.** The backup holds the content of its time. With a backup from v0.5.2 or older this refresh is required: on the old content, the new app cannot create an adventurer. Do **not** repeat the backup step: it overwrites `db2d6-backup.sql`, your only copy of the saves as they were.

Use the block for your install. Run it in the folder that holds `db2d6-backup.sql`, and go on only if it prints `Backup restored`. The web app and DAB must stay stopped until the refresh that follows has finished.

**Published images**, in your game folder:

```sh
docker compose stop webapp dab
docker compose up -d --wait database
docker compose cp db2d6-backup.sql database:/tmp/db2d6-backup.sql
docker compose exec -T database sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot < /tmp/db2d6-backup.sql && echo Backup restored'
```

Then run steps 3 to 6 of [Published images](#published-images-players).

**Docker Compose from a checkout**, in `src/`:

```sh
docker compose stop webapp dab
docker compose up -d --wait mysql
docker compose cp db2d6-backup.sql mysql:/tmp/db2d6-backup.sql
docker compose exec -T mysql sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot < /tmp/db2d6-backup.sql && echo Backup restored'
```

Then run steps 3 to 5 of [Docker Compose from a checkout](#docker-compose-from-a-checkout).

**.NET Aspire**, in the root of the repository. If the AppHost created a new MySQL container, the restore goes into that new one. **Stop the AppHost**, then run these commands, with the container name from the first one in place of `SQL_CONTAINER`:

```sh
docker ps -a --filter name=sqlsvr2d6 --format '{{.Names}}'
docker start SQL_CONTAINER
docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqladmin -uroot --wait=30 ping'
docker cp db2d6-backup.sql SQL_CONTAINER:/tmp/db2d6-backup.sql
docker exec SQL_CONTAINER sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -uroot < /tmp/db2d6-backup.sql && echo Backup restored'
```

Then, with your updated checkout, run the three commands of step 3 of [.NET Aspire](#net-aspire-apphost), followed by steps 4 and 5.

## For maintainers: release notes

GitHub release notes are written when the release is published. If the release changes `database/scripts/2-data.sql`, a CSV file or a content table compared with the previous release, add this to them:

> **Existing installs: content refresh required.** Your saves are kept, but the game content in your database does not update by itself. After upgrading, follow [Refresh the game content of an existing install](https://github.com/fboucher/2d6-dungeon-app/blob/main/docs/content-refresh.md).

Then update the "When you need it" and "Expected row counts" tables above. A new content table must be added to `database/upgrade/refresh-content.sql` and `database/upgrade/row-counts.sql`. A change to the columns of `adventurers` or `adventures` needs its own upgrade step.
