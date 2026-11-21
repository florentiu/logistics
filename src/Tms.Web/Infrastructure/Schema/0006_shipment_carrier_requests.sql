-- Expedierile cu cererea către transportator și versiune (21.11.2026).

-- Cererea către transportator (generarea AWB-ului sau anularea lui) pornită și încă fără
-- rezultat salvat. Cât există, expedierea nu primește altă cerere: un dublu clic pe „Generează
-- AWB” nu mai face două AWB-uri. Rămâne doar când transportatorul n-a dat un răspuns clar
-- (carrier_request_unknown) sau când aplicația a căzut între apel și salvare; atunci o
-- lămurește omul, după ce verifică la transportator.
ALTER TABLE shipments
    ADD COLUMN carrier_request varchar(10),
    ADD COLUMN carrier_request_at timestamp(0),
    ADD COLUMN carrier_request_by varchar(255),
    ADD COLUMN carrier_request_unknown boolean NOT NULL DEFAULT false,
    ADD CONSTRAINT shipments_carrier_request_check CHECK (
        (carrier_request IS NULL AND carrier_request_at IS NULL AND carrier_request_by IS NULL AND NOT carrier_request_unknown)
        OR (carrier_request IN ('book', 'cancel') AND carrier_request_at IS NOT NULL AND carrier_request_by IS NOT NULL));

-- Versiunea expedierii: crește la fiecare salvare; o salvare peste o versiune veche (altcineva
-- a lucrat între timp pe ea: un webhook, alt dispecer) e refuzată. Cele de până acum pornesc de la 1.
ALTER TABLE shipments ADD COLUMN version integer NOT NULL DEFAULT 1;
