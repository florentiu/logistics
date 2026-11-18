<?php

/**
 * Foile din tiplă, gata de printat (A6, sau 4 pe o pagină A4).
 *
 * @var string      $title
 * @var string      $heading
 * @var list<array> $labels
 * @var string      $format  a6 | a4
 * @var bool        $embed   doar foaia, pentru previzualizarea din aplicație
 * @var string|null $allLink
 * @var array       $query
 */
$sheets = $format === 'a4' ? array_chunk($labels, 4) : array_map(static fn ($l) => [$l], $labels);
$switch = static fn (string $f) => current_url() . '?' . http_build_query($query + ['format' => $f]);
?>
<!doctype html>
<html lang="ro">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title><?= esc($title) ?> · TMS</title>
  <style>
    /* A6 se dă în milimetri: cuvântul „A6” nu e recunoscut de toate browserele */
    @page { size: <?= $format === 'a4' ? '210mm 297mm' : '105mm 148mm' ?>; margin: 0; }

    :root { color-scheme: light; --ink: #111; --muted: #555; --line: #c9c9c9; }
    /* Bara de pe ecran ia culorile temei (Aspect); foile rămân alb-negru, pentru imprimantă */
    * { box-sizing: border-box; }
    body { margin: 0; background: var(--tms-bg, #f1f0ec); color: var(--ink); font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; }

    /* ---------- bara de sus (doar pe ecran) ---------- */
    .toolbar { position: sticky; top: 0; z-index: 1; display: flex; flex-wrap: wrap; align-items: center; gap: 10px 16px; padding: 12px 20px; background: var(--tms-surface, #fff); color: var(--tms-ink, #1d1d1b); border-bottom: 1px solid var(--tms-line, #dcdad3); font-family: var(--tms-font, system-ui, sans-serif); }
    .toolbar h1 { margin: 0; font-size: 16px; }
    .toolbar .count { color: var(--tms-ink-2, #5a5952); font-size: 14px; }
    .toolbar .spacer { flex: 1; }
    .toolbar a, .toolbar button { font: inherit; font-size: 14px; padding: 6px 12px; border-radius: var(--tms-radius, 0); border: 1px solid var(--tms-line, #dcdad3); background: var(--tms-surface, #fff); color: var(--tms-ink, #1d1d1b); text-decoration: none; cursor: pointer; }
    .toolbar .active { border-color: var(--tms-ink, #1d1d1b); outline: 1px solid var(--tms-ink, #1d1d1b); outline-offset: -2px; font-weight: 600; }
    .toolbar .print { background: var(--tms-accent, #1d1d1b); border-color: var(--tms-accent, #1d1d1b); color: var(--tms-accent-ink, #fff); font-weight: 600; }

    /* ---------- foile ---------- */
    .sheets { display: flex; flex-wrap: wrap; justify-content: center; gap: 24px; padding: 24px; }
    .sheet { background: #fff; outline: 1px solid var(--tms-ink-3, #8c8a82); }
    .sheet.a6 { width: 105mm; height: 148mm; }
    .sheet.a4 { width: 210mm; height: 297mm; display: grid; grid-template-columns: 105mm 105mm; grid-template-rows: 148.5mm 148.5mm; }
    .sheet.a4 .label { border-right: 1px dashed var(--line); border-bottom: 1px dashed var(--line); }

    /* previzualizare în aplicație: doar foaia */
    body.embed { background: #fff; }
    body.embed .sheets { display: block; padding: 0; }
    body.embed .sheet { outline: 0; }

    @media print {
      body { background: #fff; }
      .toolbar { display: none; }
      .sheets { display: block; padding: 0; }
      .sheet { outline: 0; break-after: page; }
      .sheet:last-child { break-after: auto; }
    }

    /* ---------- o foaie (A6) ---------- */
    .label { width: 105mm; height: 148mm; padding: 5mm; display: flex; flex-direction: column; gap: 2.4mm; font-size: 8.5pt; line-height: 1.25; overflow: hidden; }
    .caption { font-size: 6.5pt; font-weight: 700; letter-spacing: .06em; text-transform: uppercase; color: var(--muted); }
    .box { border: 0.3mm solid var(--ink); border-radius: 0; padding: 2mm 2.5mm; }

    .head { display: flex; align-items: center; justify-content: space-between; gap: 3mm; }
    .brand strong { display: block; font-size: 13pt; letter-spacing: .04em; }
    .count-box { text-align: center; border: 0.5mm solid var(--ink); border-radius: 0; padding: 1mm 3mm; }
    .count-box strong { display: block; font-size: 15pt; line-height: 1.1; }

    .recipient .name { font-size: 13pt; font-weight: 700; line-height: 1.15; margin: .6mm 0 .8mm; }
    .recipient .city { font-size: 11pt; font-weight: 700; }
    .muted { color: var(--muted); }

    .middle { display: grid; grid-template-columns: 30mm 1fr; gap: 3mm; align-items: center; }
    .qr svg { display: block; width: 30mm; height: 30mm; }
    .ids > div + .caption { margin-top: 1.2mm; }
    .code { font-size: 11pt; font-weight: 700; letter-spacing: .03em; }

    .transport { display: grid; grid-template-columns: 1fr auto; gap: 1mm 3mm; align-items: start; }
    .transport .what { font-size: 10pt; font-weight: 700; }
    .stop { grid-row: span 3; display: grid; place-items: center; width: 14mm; height: 14mm; border-radius: 0; background: var(--ink); color: #fff; text-align: center; }
    .stop strong { font-size: 15pt; line-height: 1; }
    .stop span { font-size: 5.5pt; letter-spacing: .05em; text-transform: uppercase; }
    .write { display: flex; align-items: flex-end; gap: 2mm; margin-top: 1mm; }
    .write .field { flex: 1; height: 6mm; border-bottom: 0.3mm solid var(--ink); font-size: 10pt; font-weight: 700; letter-spacing: .04em; display: flex; align-items: flex-end; }
    .notes { margin-top: 1mm; padding: 1mm 2mm; border-left: 0.8mm solid var(--ink); font-weight: 600; }

    .content .what { font-weight: 600; }

    .foot { margin-top: auto; display: grid; gap: 1.6mm; font-size: 7pt; }
    .sign { display: grid; grid-template-columns: 1.3fr 1fr .8fr; gap: 2mm; }
    .sign div { border-bottom: 0.3mm solid var(--ink); height: 7mm; padding-top: .3mm; font-size: 6pt; color: var(--muted); }
  </style>
  <?= service('appearance')->style() ?>
</head>
<body class="<?= $embed ? 'embed' : '' ?>">
  <?php if (! $embed) : ?>
  <div class="toolbar">
    <h1><?= esc($heading) ?></h1>
    <span class="count"><?= count($labels) ?> <?= count($labels) === 1 ? 'colet' : 'colete' ?> · livrare <?= date('d.m.Y', strtotime($query['data'])) ?></span>
    <span class="spacer"></span>
    <?php if ($allLink) : ?><a href="<?= esc($allLink, 'attr') ?>">Toate coletele comenzii</a><?php endif ?>
    <a href="<?= esc($switch('a6'), 'attr') ?>" class="<?= $format === 'a6' ? 'active' : '' ?>">A6 · o foaie pe pagină</a>
    <a href="<?= esc($switch('a4'), 'attr') ?>" class="<?= $format === 'a4' ? 'active' : '' ?>">A4 · 4 pe pagină</a>
    <button type="button" class="print" onclick="window.print()">Printează</button>
  </div>
  <?php endif ?>

  <main class="sheets">
    <?php foreach ($sheets as $sheet) : ?>
      <section class="sheet <?= $format ?>">
        <?php foreach ($sheet as $l) : ?>
          <?php $t = $l['transport'] ?>
          <article class="label">
            <div class="head">
              <div class="brand"><strong><?= esc(mb_strtoupper($l['sender']['name'])) ?></strong></div>
              <div class="count-box"><div class="caption">Colet</div><strong><?= $l['n'] ?> / <?= $l['total'] ?></strong></div>
            </div>

            <div class="box recipient">
              <div class="caption">Destinatar</div>
              <div class="name"><?= esc($l['recipient']['name']) ?></div>
              <?php if ($l['recipient']['street']) : ?><div><?= esc($l['recipient']['street']) ?></div><?php endif ?>
              <div class="city"><?= esc($l['recipient']['city']) ?>, jud. <?= esc($l['recipient']['county']) ?></div>
              <?php if ($l['recipient']['cui']) : ?><div class="muted">CUI <?= esc($l['recipient']['cui']) ?></div><?php endif ?>
            </div>

            <div class="middle">
              <div class="qr" title="<?= esc($l['link'], 'attr') ?>"><?= $l['qr'] ?></div>
              <div class="ids">
                <div class="caption">Cod colet</div>
                <div class="code"><?= esc($l['code']) ?></div>
                <div class="caption">Comanda</div>
                <div><?= esc($l['order']) ?><?= $l['received'] ? ' din ' . date('d.m.Y', strtotime($l['received'])) : '' ?></div>
                <div class="caption">Colet</div>
                <div><?= esc($l['content']['dims']) ?> · <?= esc(str_replace('.', ',', (string) $l['content']['kg'])) ?> kg</div>
              </div>
            </div>

            <div class="box transport">
              <div>
                <div class="caption">Transport · livrare <?= date('d.m.Y', strtotime($l['date'])) ?></div>
                <div class="what"><?= esc($t['label']) ?><?= $t['plate'] ? ' · ' . esc($t['plate']) : '' ?></div>
              </div>
              <?php if ($t['method'] === 'flota' && $t['stop']) : ?>
                <div class="stop"><div><span>Oprirea</span><br><strong><?= esc((string) $t['stop']) ?></strong></div></div>
                <div class="muted">Cursa → <?= esc($t['destination']) ?> · oprirea <?= esc((string) $t['stop']) ?> din <?= esc((string) $t['stops']) ?></div>
                <?php if ($t['uitRequired'] || $t['uit'] !== '') : ?>
                  <div class="write"><span class="caption">UIT e-Transport</span><span class="field"><?= esc($t['uit']) ?></span></div>
                <?php else : ?>
                  <div class="muted">UIT e-Transport: nu e necesar (sub prag)</div>
                <?php endif ?>
              <?php elseif (in_array($t['method'], ['platforma', 'curier'], true)) : ?>
                <div class="write"><span class="caption">AWB</span><span class="field"><?= esc($t['awb']) ?></span></div>
              <?php endif ?>
            </div>

            <div class="content">
              <div class="caption">Conținut</div>
              <div class="what"><?= esc($l['content']['name']) ?> — <?= esc($l['content']['qty']) ?> <?= esc($l['content']['unit']) ?></div>
              <?php if ($l['notes'] !== '') : ?><div class="notes"><?= esc($l['notes']) ?></div><?php endif ?>
            </div>

            <div class="foot">
              <div class="muted">
                <strong>Expeditor:</strong> <?= esc($l['sender']['name']) ?>
                · <?= $l['sender']['street'] ? esc($l['sender']['street']) . ', ' : '' ?><?= esc($l['sender']['city']) ?>, jud. <?= esc($l['sender']['county']) ?>
                <?= $l['sender']['cui'] ? ' · CUI ' . esc($l['sender']['cui']) : '' ?>
              </div>
              <div class="sign"><div>Primit de (nume)</div><div>Semnătura</div><div>Data</div></div>
            </div>
          </article>
        <?php endforeach ?>
      </section>
    <?php endforeach ?>
  </main>
</body>
</html>
