-- Date fictive pentru capturile de referință. Se încarcă în baza logistics_visual.
-- Orele scrise ca text sunt ora României (baza le ține ca momente).
SET TIME ZONE 'Europe/Bucharest';

INSERT INTO arrivals (number, supplier, expected_at, slot_minutes, dock, plate, status, announced_at, arrived_at)
VALUES
  ('AV-1701', 'Furnizor Nord SRL', '2026-11-18 08:30', 30, 1, 'B 17 LOG', 'at_gate', '2026-11-18 07:00', '2026-11-18 08:25'),
  ('AV-1702', 'Distribuție Vest SRL', '2026-11-18 09:15', 45, 2, 'CJ 28 LOG', 'scheduled', '2026-11-18 07:15', NULL),
  ('AV-1703', 'Ambalaje Central SRL', '2026-11-18 10:00', 30, 3, 'BV 32 LOG', 'received', '2026-11-18 07:20', '2026-11-18 09:53')
ON CONFLICT (number) DO NOTHING;

INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected)
SELECT id, 1, 'AMB-01', 'Cutii carton', 'BUC', 48 FROM arrivals WHERE number IN ('AV-1701', 'AV-1702')
ON CONFLICT (arrival_id, code) DO NOTHING;

INSERT INTO locations (code, rack_row, rack_column, rack_level)
VALUES ('A-01-01', 'A', 1, 1)
ON CONFLICT (code) DO NOTHING;

-- 52 de expedieri pentru paginare, derulare și acțiunile din ultima coloană.
INSERT INTO orders (number, received_at, client, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages)
SELECT 'EXP-V' || lpad(n::text, 3, '0'), '2026-11-18 08:00'::timestamp + n * interval '1 minute',
       (ARRAY['Distribuție Nord SRL', 'Ambalaje Central SRL', 'Logistica Vest SRL'])[1 + n % 3],
       (ARRAY['Brașov', 'Cluj-Napoca', 'Sibiu'])[1 + n % 3],
       (ARRAY['BV', 'CJ', 'SB'])[1 + n % 3], 'transilvania', 46.07, 23.58, 1 + n % 4, 6, 0.02, '[]'
FROM generate_series(1, 52) AS n
ON CONFLICT (number) DO NOTHING;

INSERT INTO shipments (order_number, plan_date, carrier_id, status, awb, parcels, created_at, updated_at)
SELECT 'EXP-V' || lpad(n::text, 3, '0'), '2026-11-18',
       CASE WHEN n % 2 = 0 THEN 'curier' ELSE 'platforma' END,
       (ARRAY['in_transit', 'ready', 'booked'])[1 + n % 3],
       CASE WHEN n % 3 <> 1 THEN 'AWB-' || (10000 + n)::text END, 1 + n % 4, '2026-11-18 10:00',
       '2026-11-18 10:00'::timestamp + n * interval '1 minute'
FROM generate_series(1, 52) AS n
WHERE NOT EXISTS (SELECT 1 FROM shipments WHERE order_number = 'EXP-V' || lpad(n::text, 3, '0'));

-- Aviz și listă cu multe poziții pentru verificarea derulării pe tabletă.
INSERT INTO arrivals (number, supplier, expected_at, slot_minutes, dock, plate, status, announced_at, arrived_at, docked_at)
VALUES ('AV-TAB-01', 'Furnizor Nord SRL', '2026-11-19 08:00', 45, 2, 'B 17 LOG', 'unloading',
        '2026-11-19 07:00', '2026-11-19 07:50', '2026-11-19 08:05')
ON CONFLICT (number) DO NOTHING;

INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected)
SELECT a.id, n, 'AMB-T' || lpad(n::text, 2, '0'),
       (ARRAY['Bandă adezivă', 'Cutii carton', 'Folie stretch'])[(n - 1) % 3 + 1] || ' ' || lpad(n::text, 2, '0'), 'BUC', 48
FROM arrivals a CROSS JOIN generate_series(1, 18) AS n
WHERE a.number = 'AV-TAB-01'
ON CONFLICT (arrival_id, code) DO NOTHING;

INSERT INTO picks (order_number, client, status, created_at)
VALUES ('CMD-TAB-01', 'Distribuție Nord SRL', 'open', '2026-11-19 09:30')
ON CONFLICT (order_number) DO NOTHING;

INSERT INTO pick_lines (pick_id, position, sku, name, unit, quantity, location)
SELECT p.id, n - 1, 'AMB-T' || lpad(n::text, 2, '0'),
       (ARRAY['Bandă adezivă', 'Cutii carton', 'Folie stretch'])[(n - 1) % 3 + 1] || ' ' || lpad(n::text, 2, '0'), 'BUC',
       2 + n % 4, CASE WHEN n < 15 THEN 'A-01-01' END
FROM picks p CROSS JOIN generate_series(1, 15) AS n
WHERE p.order_number = 'CMD-TAB-01' AND NOT EXISTS (SELECT 1 FROM pick_lines l WHERE l.pick_id = p.id);

-- Produse recepționate pentru lista de depozitare pe tabletă.
INSERT INTO stock (location, product_code, product_name, unit, quantity, since)
SELECT 'RECEPTIE', 'AMB-D' || lpad(n::text, 2, '0'),
       (ARRAY['Cutii carton', 'Separatoare carton', 'Folie stretch', 'Bandă adezivă'])[(n - 1) % 4 + 1] || ' ' || lpad(n::text, 2, '0'),
       'BUC', 24 * (1 + n % 4), '2026-11-19 09:00'::timestamp + n * interval '1 minute'
FROM generate_series(1, 24) AS n
ON CONFLICT (location, product_code, since) DO NOTHING;

-- O cursă cu multe opriri, un transportator care așteaptă și unul încărcat.
INSERT INTO vehicles (id, plate, type, cargo_l, cargo_w, cargo_h, payload, driver, sort)
VALUES ('VIZ-INC', 'B 42 LOG', 'Dubă', 420, 190, 190, 1200, 'Ion Popescu', 1)
ON CONFLICT (id) DO NOTHING;

INSERT INTO orders (number, received_at, client, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages)
SELECT 'INC-V' || lpad(n::text, 2, '0'), '2026-11-19 09:00'::timestamp + n * interval '1 minute',
       (ARRAY['Distribuție Nord SRL', 'Ambalaje Central SRL', 'Logistica Vest SRL'])[1 + n % 3],
       (ARRAY['Brașov', 'Cluj-Napoca', 'Sibiu'])[1 + n % 3],
       (ARRAY['BV', 'CJ', 'SB'])[1 + n % 3], 'transilvania', 46.07, 23.58, 2, 12, 0.04,
       '[{"l":40,"w":30,"h":17,"kg":6},{"l":40,"w":30,"h":17,"kg":6}]'
FROM generate_series(1, 13) AS n
ON CONFLICT (number) DO NOTHING;

INSERT INTO orders (number, received_at, client, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages, lines)
VALUES ('CMD-TAB-01', '2026-11-19 09:20', 'Distribuție Nord SRL', 'Brașov', 'BV', 'transilvania', 45.65, 25.60,
        1, 6, 0.02, '[{"l":40,"w":30,"h":17,"kg":6}]', '[{"sku":"AMB-T15","name":"Folie stretch 15","qty":5}]')
ON CONFLICT (number) DO NOTHING;

INSERT INTO plans (plan_date, confirmed_at)
VALUES ('2026-11-19', '2026-11-19 07:15')
ON CONFLICT (plan_date) DO NOTHING;

INSERT INTO plan_items (plan_date, order_number, method, vehicle_id, stop, reason)
SELECT '2026-11-19', 'INC-V' || lpad(n::text, 2, '0'), 'flota', 'VIZ-INC', n, ''
FROM generate_series(1, 12) AS n
WHERE NOT EXISTS (
  SELECT 1 FROM plan_items WHERE plan_date = '2026-11-19' AND order_number = 'INC-V' || lpad(n::text, 2, '0')
);

INSERT INTO plan_items (plan_date, order_number, method, reason)
SELECT '2026-11-19', number, method, ''
FROM (VALUES ('CMD-TAB-01', 'platforma'), ('INC-V13', 'curier')) AS items(number, method)
WHERE NOT EXISTS (
  SELECT 1 FROM plan_items WHERE plan_date = '2026-11-19' AND order_number = items.number
);

INSERT INTO loads (plan_date, load_key, title, orders, parcels, loaded_at, user_name)
VALUES ('2026-11-19', 'curier', 'Curier', 1, 2, '2026-11-19 10:30', 'Ana Popescu')
ON CONFLICT (plan_date, load_key) DO NOTHING;

-- Rafturi libere, ocupate și blocate, cu două niveluri.
INSERT INTO locations (code, rack_row, rack_column, rack_level, blocked_reason)
SELECT rack || '-' || lpad(col::text, 2, '0') || '-' || level::text, rack, col, level,
       CASE WHEN (rack, col, level) = ('B', 3, 2) THEN 'Inventar în curs'
            WHEN (rack, col, level) = ('B', 7, 1) THEN 'Traversă deteriorată' END
FROM (VALUES ('A', 4), ('B', 8)) AS rows(rack, width)
CROSS JOIN LATERAL generate_series(1, width) AS col
CROSS JOIN generate_series(1, 2) AS level
WHERE (rack, col, level) NOT IN (('A', 1, 1), ('A', 4, 2))
ON CONFLICT (code) DO NOTHING;

INSERT INTO stock (location, product_code, product_name, unit, quantity, since)
VALUES
  ('A-01-2', 'AMB-S20', 'Cutii carton 60 × 40', 'BUC', 48, '2026-11-19 10:00'),
  ('A-02-2', 'AMB-S22', 'Separatoare carton', 'BUC', 72, '2026-11-19 10:00'),
  ('A-03-1', 'AMB-S21', 'Bandă adezivă transparentă', 'BUC', 24, '2026-11-19 10:00'),
  ('A-04-1', 'AMB-S34', 'Colțare carton', 'BUC', 18, '2026-11-19 10:00'),
  ('B-01-2', 'AMB-S14', 'Folie stretch', 'BUC', 36, '2026-11-19 10:00'),
  ('B-03-2', 'AMB-S10', 'Cutii carton întărit', 'BUC', 60, '2026-11-19 10:00'),
  ('B-03-2', 'AMB-S90', 'Folie de protecție', 'KG', 12.5, '2026-11-19 10:00'),
  ('B-04-2', 'AMB-S23', 'Plicuri cu bule', 'BUC', 96, '2026-11-19 10:00'),
  ('B-02-1', 'AMB-S22', 'Separatoare carton', 'BUC', 20, '2026-11-19 10:00'),
  ('B-08-1', 'AMB-S45', 'Paleți lemn', 'BUC', 12, '2026-11-19 10:00')
ON CONFLICT (location, product_code, since) DO NOTHING;

-- Registrul aceleiași zile, cu intrare, depozitare, culegere și încărcare pentru fiecare produs.
INSERT INTO stock_moves (at, kind, product_code, product_name, unit, quantity, from_location, to_location, reference, user_name)
SELECT '2026-11-19 07:30'::timestamptz + batch * interval '15 minutes' + step.position * interval '2 minutes',
       step.kind, 'AMB-M' || lpad(batch::text, 2, '0'),
       (ARRAY['Cutii carton', 'Separatoare carton', 'Folie stretch', 'Bandă adezivă', 'Colțare carton', 'Plicuri cu bule', 'Folie de protecție'])[batch],
       CASE WHEN batch = 7 THEN 'KG' ELSE 'BUC' END,
       CASE WHEN batch = 7 THEN step.quantity / 2.0 ELSE step.quantity END,
       step.origin, step.destination,
       CASE WHEN step.document = '' THEN '' ELSE step.document || lpad(batch::text, 2, '0') END,
       CASE WHEN step.position <= 2 THEN 'Ana Popescu' ELSE 'Ion Ionescu' END
FROM generate_series(1, 7) AS batch
CROSS JOIN (VALUES (1, 'receipt', NULL, 'RECEPTIE', 'AV-M', 48),
                   (2, 'putaway', 'RECEPTIE', 'A-02-1', '', 48),
                   (3, 'pick', 'A-02-1', 'EXPEDIERE', 'CMD-M', 25),
                   (4, 'dispatch', 'EXPEDIERE', NULL, 'CMD-M', 25))
           AS step(position, kind, origin, destination, document, quantity)
WHERE NOT EXISTS (
  SELECT 1 FROM stock_moves
  WHERE product_code = 'AMB-M' || lpad(batch::text, 2, '0') AND kind = step.kind
);

-- Avize pentru lista de neconformități, dintr-o altă zi decât capturile Sosiri.
INSERT INTO arrivals (number, supplier, expected_at, slot_minutes, dock, status, announced_at, received_at)
SELECT 'AV-NC' || lpad(n::text, 2, '0'),
       (ARRAY['Ambalaje Central SRL', 'Distribuție Vest SRL', 'Furnizor Nord SRL'])[1 + (n - 1) % 3],
       '2026-11-20 08:00'::timestamptz, 45, 1, 'received', '2026-11-20 07:00',
       '2026-11-20 08:15'::timestamptz + n * interval '3 minutes'
FROM generate_series(1, 14) AS n
ON CONFLICT (number) DO NOTHING;

INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected, received, damaged)
SELECT a.id, 1, 'NC-' || lpad(n::text, 2, '0'),
       CASE WHEN n = 1 THEN 'Folie de protecție'
            ELSE (ARRAY['Plicuri cu bule', 'Separatoare carton', 'Bandă adezivă'])[1 + n % 3] END,
       CASE WHEN n = 1 THEN 'KG' ELSE 'BUC' END,
       48, CASE WHEN n = 1 THEN 44.5 ELSE 47 + n % 4 END,
       CASE WHEN n = 1 THEN 1.5 ELSE 1 END
FROM generate_series(1, 14) AS n
JOIN arrivals a ON a.number = 'AV-NC' || lpad(n::text, 2, '0')
ON CONFLICT (arrival_id, code) DO NOTHING;

INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected, received)
SELECT id, 2, 'NC-PL', 'Paleți returnabili', 'BUC', 50, 53
FROM arrivals WHERE number = 'AV-NC01'
ON CONFLICT (arrival_id, code) DO NOTHING;

INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected, received)
SELECT id, 3, 'NC-OK', 'Bandă de sigilare', 'BUC', 24, 24
FROM arrivals WHERE number = 'AV-NC01'
ON CONFLICT (arrival_id, code) DO NOTHING;

-- O zi de programări la rampe, cu două intervale suprapuse la Rampa 1.
INSERT INTO arrivals (number, supplier, expected_at, slot_minutes, dock, plate, status, announced_at, arrived_at, docked_at, received_at)
VALUES
  ('AV-RP01', 'Ambalaje Central SRL', '2026-11-16 07:00', 90, 1, NULL, 'scheduled', '2026-11-16 06:00', NULL, NULL, NULL),
  ('AV-RP02', 'Distribuție Vest SRL', '2026-11-16 07:45', 90, 1, 'CJ 28 LOG', 'at_gate', '2026-11-16 06:00', '2026-11-16 07:38', NULL, NULL),
  ('AV-RP03', 'Furnizor Nord SRL', '2026-11-16 08:15', 90, 2, 'B 17 LOG', 'received', '2026-11-16 06:00', '2026-11-16 08:00', '2026-11-16 08:20', '2026-11-16 09:30'),
  ('AV-RP04', 'Textil Prod SRL', '2026-11-16 09:00', 90, 3, 'BV 32 LOG', 'unloading', '2026-11-16 06:00', '2026-11-16 08:54', '2026-11-16 09:12', NULL),
  ('AV-RP05', 'Distribuție Sud SRL', '2026-11-16 10:00', 90, NULL, 'AG 21 LOG', 'at_gate', '2026-11-16 06:00', '2026-11-16 09:55', NULL, NULL),
  ('AV-RP06', 'Logistica Vest SRL', '2026-11-16 16:30', 90, 3, 'TM 52 LOG', 'received', '2026-11-16 06:00', '2026-11-16 16:24', '2026-11-16 16:32', '2026-11-16 17:45')
ON CONFLICT (number) DO NOTHING;

-- Acțiuni pentru pagina Istoric, separate de scenariile care scriu în jurnal.
INSERT INTO history (at, user_name, action, subject, details)
SELECT '2026-11-15 09:00'::timestamptz + n * interval '3 minutes',
       (ARRAY['Ion Ionescu', 'Ana Popescu', 'Maria Dumitrescu'])[1 + n % 3],
       CASE n % 4 WHEN 0 THEN 'arrival.checked_in' WHEN 1 THEN 'arrival.docked'
                  WHEN 2 THEN 'arrival.received' ELSE 'arrival.resolved' END,
       'AV-I' || lpad(n::text, 2, '0'),
       CASE n % 4 WHEN 0 THEN '{"supplier":"Ambalaje Central SRL", "plate":"CJ 28 LOG"}'::json
                  WHEN 1 THEN '{"dock":2, "plate":"BV 32 LOG"}'::json
                  WHEN 2 THEN '{"lines":3, "issues":["Folie de protecție: lipsă 3,5 KG", "Paleți returnabili: în plus 3 BUC"]}'::json
                  ELSE json_build_object('note', 'Furnizorul a confirmat diferența cantitativă și va trimite marfa lipsă la următoarea livrare. Recepția a fost închisă cu procesul-verbal PV-2026-' || n || '.') END
FROM generate_series(1, 55) AS n
WHERE NOT EXISTS (SELECT 1 FROM history WHERE subject = 'AV-I' || lpad(n::text, 2, '0'));

-- Comenzi pentru editarea foilor și a doua pagină la tipărire A4.
INSERT INTO orders (number, received_at, client, street, street_no, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages, lines)
VALUES
  ('FOI-V01', '2026-11-17 10:00', 'Distribuție Regională Brașov SRL', 'Str. Hărmanului', '48', 'Brașov', 'BV', 'transilvania',
   45.65, 25.60, 5, 34, 0.18, '[{"l":40,"w":30,"h":25,"kg":6.5},{"l":60,"w":40,"h":35,"kg":9.5},{"l":40,"w":30,"h":25,"kg":6},{"l":40,"w":30,"h":25,"kg":6},{"l":40,"w":30,"h":25,"kg":6}]',
   '[{"sku":"AMB-40","name":"Cutii carton","qty":12}]'),
  ('FOI-V02', '2026-11-17 10:10', 'Ambalaje Central SRL', 'Str. Depozitului', '15', 'Ploiești', 'PH', 'muntenia',
   44.94, 26.03, 1, 4, 0.02, '[{"l":40,"w":30,"h":17,"kg":4}]',
   '[{"sku":"AMB-41","name":"Bandă adezivă","qty":8}]')
ON CONFLICT (number) DO NOTHING;
