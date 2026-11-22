-- Se intră doar prin contul firmei (OpenID Connect): conturile nu mai au parolă și nu se mai
-- blochează după parole greșite. Un cont de dinainte se leagă de omul de la furnizor la prima
-- lui intrare, după email (user_logins). Aplicația folosește security_stamp pentru validarea sesiunilor.
ALTER TABLE users
    DROP COLUMN password_hash,
    DROP COLUMN access_failed_count,
    DROP COLUMN lockout_end,
    DROP COLUMN lockout_enabled;
