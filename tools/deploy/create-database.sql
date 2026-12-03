-- Crea los roles y una base del middleware (doc 03 §1, doc 11 §4.2 paso 6). Se corre una vez, con el usuario postgres.
-- Se puede volver a correr: lo que ya existe no se toca, salvo las claves, que se vuelven a fijar.
--
-- Lo llama New-LabDatabase.ps1. Recibe:
--   db_name: nombre de la base, como variable de psql (-v db_name=...).
--   Las claves, desde variables de entorno (LAB_OWNER_PASSWORD, LAB_APP_PASSWORD, LAB_PURGE_PASSWORD),
--   para que no queden a la vista en la línea de comandos.
--
-- Los roles son del servidor, no de una base: si hay dos bases (desarrollo y pruebas), las dos usan los mismos.
--   lab_owner: dueño de las tablas; aplica las migraciones.
--   lab_app:   el servicio. Los permisos sobre cada tabla los da la migración (no puede editar ni borrar lo recibido).
--   lab_purge: la purga de retención (H12).

\set ON_ERROR_STOP on

\getenv owner_password LAB_OWNER_PASSWORD
\getenv app_password LAB_APP_PASSWORD
\getenv purge_password LAB_PURGE_PASSWORD

SELECT 'CREATE ROLE lab_owner' WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'lab_owner') \gexec
SELECT 'CREATE ROLE lab_app' WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'lab_app') \gexec
SELECT 'CREATE ROLE lab_purge' WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'lab_purge') \gexec

ALTER ROLE lab_owner LOGIN PASSWORD :'owner_password';
ALTER ROLE lab_app LOGIN PASSWORD :'app_password';
ALTER ROLE lab_purge LOGIN PASSWORD :'purge_password';

SELECT format('CREATE DATABASE %I OWNER lab_owner ENCODING ''UTF8''', :'db_name')
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = :'db_name') \gexec

-- Solo los roles del middleware pueden conectarse a la base.
REVOKE ALL ON DATABASE :"db_name" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db_name" TO lab_app, lab_purge;
