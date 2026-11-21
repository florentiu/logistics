-- Depozitul cu mai mulți oameni lucrând deodată (21.11.2026).

-- Stocul nu iese niciodată negativ. DbWarehouseRepository refuză mișcarea care ar scoate mai
-- mult decât e și șterge rândurile ajunse la zero, deci tot ce rămâne e pozitiv; regula din
-- bază e ultima apărare, sub cea din aplicație. Un rând fără nimic n-ar trebui să existe
-- (aplicația le-a șters mereu) și nu înseamnă stoc: se scoate înainte, ca regula să se poată pune.
DELETE FROM stock WHERE quantity <= 0;
ALTER TABLE stock ADD CONSTRAINT stock_quantity_positive CHECK (quantity > 0);

-- Versiunea listei de culegere: crește la fiecare salvare, iar o salvare peste o versiune veche
-- (altcineva a lucrat între timp pe listă) e refuzată. Listele de până acum pornesc de la 1.
ALTER TABLE picks ADD COLUMN version integer NOT NULL DEFAULT 1;
