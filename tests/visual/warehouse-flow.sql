-- Se rulează pe baza dedicată testelor Playwright. Reface doar datele fictive ale acestui flux.
BEGIN;
-- orele scrise ca text sunt ora României (baza le ține ca momente)
SET LOCAL TIME ZONE 'Europe/Bucharest';

DELETE FROM history WHERE subject IN ('AV-E2E-DEP', 'CMD-E2E-DEP', 'AMB-E2E-DEP');
DELETE FROM history WHERE action = 'load.done' AND subject = 'Platformă curierat' AND details::jsonb->>'plan' = '2026-11-20';
DELETE FROM loads WHERE plan_date = '2026-11-20' AND load_key = 'platforma';
DELETE FROM plan_items WHERE order_number = 'CMD-E2E-DEP';
DELETE FROM stock_moves WHERE product_code = 'AMB-E2E-DEP';
DELETE FROM stock WHERE product_code = 'AMB-E2E-DEP';
DELETE FROM picks WHERE order_number = 'CMD-E2E-DEP';
DELETE FROM arrivals WHERE number = 'AV-E2E-DEP';

WITH aviz AS (
  INSERT INTO arrivals (number, supplier, expected_at, slot_minutes, dock, plate, status, announced_at, arrived_at, docked_at)
  VALUES ('AV-E2E-DEP', 'Ambalaje Central SRL', '2026-11-20 08:00', 45, 1, 'BV 32 TMS', 'unloading',
          '2026-11-20 07:00', '2026-11-20 07:50', '2026-11-20 08:05')
  RETURNING id
)
INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected)
SELECT id, 1, 'AMB-E2E-DEP', 'Cutii carton 60 × 40', 'BUC', 20 FROM aviz;

-- Culegerea caută comenzile recente după ora României.
INSERT INTO orders (number, received_at, client, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages, lines)
VALUES ('CMD-E2E-DEP', CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Bucharest', 'Distribuție Nord SRL', 'Brașov', 'BV',
        'transilvania', 45.65, 25.60, 1, 6, 0.02, '[{"l":40,"w":30,"h":17,"kg":6}]',
        '[{"sku":"AMB-E2E-DEP","name":"Cutii carton 60 × 40","qty":8}]')
ON CONFLICT (number) DO UPDATE SET received_at = EXCLUDED.received_at, packages = EXCLUDED.packages, lines = EXCLUDED.lines;

INSERT INTO plans (plan_date, confirmed_at)
VALUES ('2026-11-20', '2026-11-20 16:30')
ON CONFLICT (plan_date) DO NOTHING;

INSERT INTO plan_items (plan_date, order_number, method, reason)
VALUES ('2026-11-20', 'CMD-E2E-DEP', 'platforma', '');

COMMIT;
