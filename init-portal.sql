-- Runs once on an empty production volume. The API never receives the administrator password.
\getenv portal_password PORTAL_PASSWORD
CREATE ROLE portal LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'portal_password';
GRANT CONNECT ON DATABASE portal TO portal;
GRANT USAGE, CREATE ON SCHEMA public TO portal;
