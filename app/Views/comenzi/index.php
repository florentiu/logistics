<?php

/**
 * @var list<array<string, mixed>>        $orders
 * @var CodeIgniter\Pager\Pager           $pager
 * @var array<string, mixed>              $totals
 * @var array<string, string>             $zones
 * @var array<string, string>             $methods
 * @var array<string, array>              $transport
 * @var array<string, string>             $schedule
 * @var list<int>                         $perPages
 * @var array<string, mixed>              $filters
 * @var string|null                       $message
 */
$fmt  = static fn ($n, int $d = 0) => number_format((float) $n, $d, ',', '.');
$page = $pager->getCurrentPage();
$per  = $filters['pe_pagina'];
$from = $totals['orders'] ? ($page - 1) * $per + 1 : 0;
$to   = min($page * $per, (int) $totals['orders']);
?>
<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div data-module="orders" data-schedule="<?= esc(json_encode($schedule), 'attr') ?>">
  <?php if ($message) : ?>
    <div class="alert alert-success alert-dismissible fade show py-2 small" role="status">
      <?= esc($message) ?>
      <button type="button" class="btn-close py-2" data-bs-dismiss="alert" aria-label="Închide"></button>
    </div>
  <?php endif ?>

  <div class="page-toolbar">
    <form method="get" action="<?= site_url('comenzi') ?>" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="date" name="data" value="<?= esc($filters['data'], 'attr') ?>" class="form-control form-control-sm" aria-label="Ziua">
      <input type="search" name="q" value="<?= esc($filters['q'], 'attr') ?>" class="form-control form-control-sm" placeholder="Caută nr., client sau oraș" aria-label="Caută">
      <select name="zona" class="form-select form-select-sm" aria-label="Zonă">
        <option value="">Toate zonele</option>
        <?php foreach ($zones as $id => $name) : ?>
          <option value="<?= esc($id, 'attr') ?>"<?= $filters['zona'] === $id ? ' selected' : '' ?>><?= esc($name) ?></option>
        <?php endforeach ?>
      </select>
      <select name="metoda" class="form-select form-select-sm" aria-label="Transport">
        <option value="">Toate transporturile</option>
        <?php foreach ($methods as $id => $name) : ?>
          <option value="<?= esc($id, 'attr') ?>"<?= $filters['metoda'] === $id ? ' selected' : '' ?>><?= esc($name) ?></option>
        <?php endforeach ?>
      </select>
      <select name="pe_pagina" class="form-select form-select-sm" aria-label="Pe pagină">
        <?php foreach ($perPages as $n) : ?>
          <option value="<?= $n ?>"<?= $per === $n ? ' selected' : '' ?>><?= $n ?> pe pagină</option>
        <?php endforeach ?>
      </select>
      <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
    </form>

    <span class="ms-auto" data-ref="phase"></span>
    <form method="post" action="<?= site_url('comenzi/simuleaza') ?>">
      <?= csrf_field() ?>
      <button type="submit" class="btn btn-sm btn-primary">Simulează o comandă nouă</button>
    </form>
  </div>

  <div class="tms-card table-scroll">
    <table class="table table-striped table-hover align-middle tms-table orders-table">
      <thead>
        <tr>
          <th>Nr.</th>
          <th>Ora</th>
          <th>Client</th>
          <th>Localitate</th>
          <th>Zonă</th>
          <th class="num">Colete</th>
          <th class="num">Volum</th>
          <th>Transport</th>
          <th>Motiv</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        <?php foreach ($orders as $o) : ?>
          <tr data-order="<?= esc($o['number'], 'attr') ?>">
            <td class="mono fw-medium"><?= esc($o['number']) ?></td>
            <td><?= substr($o['received_at'], 11, 5) ?></td>
            <td><?= esc($o['client']) ?></td>
            <td><?= esc($o['city']) ?>, <?= esc($o['county']) ?></td>
            <td><?= esc($zones[$o['zone']] ?? $o['zone']) ?></td>
            <td class="num"><?= $fmt($o['parcels']) ?></td>
            <td class="num"><?= $fmt($o['volume_m3'], 1) ?> m³</td>
            <?php $t = $transport[$o['number']] ?>
            <td>
              <?php if ($t['method'] === 'maine') : ?>
                <span class="badge text-bg-light border">Mâine</span>
              <?php elseif ($t['method']) : ?>
                <span class="badge method-badge method-badge-<?= esc($t['method'], 'attr') ?>"><?= esc(Tms\Planning\Planner::METHOD_ONE[$t['method']]) ?></span>
              <?php else : ?>
                <span class="cell-muted">—</span>
              <?php endif ?>
            </td>
            <td class="cell-muted orders-reason"><?= esc($t['reason']) ?></td>
            <td><a class="btn btn-sm btn-outline-secondary icon-btn" href="<?= site_url('foi-colete?colet=' . $o['number'] . '-01') ?>" title="Foi colete" aria-label="Foi colete pentru <?= esc($o['number'], 'attr') ?>"><svg class="icon" viewBox="0 0 24 24"><path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/></svg></a></td>
          </tr>
        <?php endforeach ?>

        <?php if (! $orders) : ?>
          <tr><td colspan="10" class="text-center cell-muted py-4">Nicio comandă pentru filtrele alese.</td></tr>
        <?php endif ?>
      </tbody>
    </table>
  </div>

  <div class="d-flex flex-wrap align-items-center gap-3 mt-3">
    <span class="small text-body-secondary">
      <?php if ($totals['orders']) : ?>
        <?= $fmt($from) ?>–<?= $fmt($to) ?> din <?= $fmt($totals['orders']) ?> comenzi · <?= $fmt($totals['parcels']) ?> colete · <?= $fmt($totals['m3'], 1) ?> m³
      <?php else : ?>
        0 comenzi
      <?php endif ?>
    </span>
    <div class="ms-auto"><?= $pager->links('default', 'bootstrap') ?></div>
  </div>
</div>
<?= $this->endSection() ?>
