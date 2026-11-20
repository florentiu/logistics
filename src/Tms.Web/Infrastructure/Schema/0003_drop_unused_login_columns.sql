-- Fără coloanele și tabela pentru funcțiile de autentificare care n-au existat niciodată
-- (hotărât pe 21.11.2026, după migrare). Le lăsase schema Laravel (Fortify), unde verificarea
-- emailului, autentificarea în doi pași și passkey-urile erau oprite. Nu le citește și nu le
-- scrie nimic. Dacă vin funcțiile acestea, își fac tabelele lor, într-un script nou.

DROP TABLE IF EXISTS passkeys;

ALTER TABLE users
    DROP COLUMN IF EXISTS email_verified_at,
    DROP COLUMN IF EXISTS two_factor_secret,
    DROP COLUMN IF EXISTS two_factor_recovery_codes,
    DROP COLUMN IF EXISTS two_factor_confirmed_at;
