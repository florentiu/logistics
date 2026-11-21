-- Identitățile de la furnizorul de identitate al firmei (OpenID Connect: Entra ID, ADFS,
-- Keycloak), legate de conturi. O identitate e emitentul (login_provider, claim-ul iss) și
-- subiectul (provider_key, claim-ul sub); un cont poate avea câte una de la fiecare emitent,
-- de pildă după mutarea firmei de la ADFS la Entra ID.
CREATE TABLE user_logins (
    login_provider text NOT NULL,
    provider_key text NOT NULL,
    provider_display_name text,
    user_id bigint NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    created_at timestamptz NOT NULL,
    PRIMARY KEY (login_provider, provider_key),
    UNIQUE (user_id, login_provider)
);
