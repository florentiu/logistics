-- Stocul pe loturi de intrare (21.11.2026), ca să se culeagă întâi marfa cea mai veche (FIFO).
--
-- Până acum un rând era tot produsul dintr-o locație, iar since se rescria la fiecare mișcare:
-- după o culegere parțială, raftul cu marfa cea mai veche părea cel mai nou, iar listele
-- următoare luau din marfa nouă. Acum un rând e un lot: marfa unui produs dintr-o locație,
-- intrată în depozit la aceeași oră (since = ora recepției). Mișcările iau loturile cele mai
-- vechi și le duc cu ora lor (DbWarehouseRepository).
--
-- Rândurile de până acum devin câte un lot, cu ora pe care o aveau: ora adevărată a recepției
-- nu se mai poate afla din ele.
ALTER TABLE stock DROP CONSTRAINT stock_location_product_code_unique;
ALTER TABLE stock ADD CONSTRAINT stock_location_product_code_since_unique UNIQUE (location, product_code, since);
