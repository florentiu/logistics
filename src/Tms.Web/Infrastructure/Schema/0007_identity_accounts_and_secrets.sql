-- Conturile pe coloanele ASP.NET Core Identity și secretele firmei într-o tabelă a lor.
--
-- Utilizatorii: emailul rămâne cum a fost scris, iar căutarea se face după forma lui
-- normalizată (normalized_email, unică). security_stamp se schimbă la schimbarea parolei și
-- scoate contul din toate sesiunile; access_failed_count, lockout_end și lockout_enabled
-- blochează contul pentru câteva minute după prea multe parole greșite.
--
-- Cheile Data Protection se criptează de acum cu certificatul instalării: cele vechi nu se mai
-- pot citi, deci se șterg (toată lumea intră din nou în cont), iar secretele protejate cu ele
-- trebuie puse din nou din Setări.

DELETE FROM data_protection_keys;

DELETE FROM settings WHERE name = 'secrets';

CREATE TABLE secrets (
    name varchar(100) CONSTRAINT secrets_pkey PRIMARY KEY,
    value text NOT NULL
);

ALTER TABLE users RENAME COLUMN password TO password_hash;

ALTER TABLE users
    DROP COLUMN remember_token,
    DROP CONSTRAINT users_email_unique,
    ADD COLUMN normalized_email varchar(255),
    ADD COLUMN security_stamp varchar(100),
    ADD COLUMN access_failed_count integer NOT NULL DEFAULT 0,
    ADD COLUMN lockout_end timestamptz,
    ADD COLUMN lockout_enabled boolean NOT NULL DEFAULT true;

UPDATE users
SET normalized_email = upper(email),
    security_stamp = upper(replace(gen_random_uuid()::text, '-', ''));

ALTER TABLE users
    ALTER COLUMN normalized_email SET NOT NULL,
    ALTER COLUMN security_stamp SET NOT NULL;

CREATE UNIQUE INDEX users_normalized_email_key ON users (normalized_email);
