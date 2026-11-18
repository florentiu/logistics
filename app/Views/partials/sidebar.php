<?php
/**
 * Meniul din stânga.
 * Pentru o pagină nouă: adaugi ruta în app/Config/Routes.php și un rând aici.
 * Linkul activ se marchează automat după URL-ul curent.
 */
$menu = [
    '' => [
        ['url' => '/', 'label' => 'Panou principal', 'icon' => '<rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/>'],
    ],
    'Operațiuni' => [
        ['url' => 'comenzi', 'label' => 'Comenzi', 'icon' => '<rect x="5" y="4" width="14" height="17" rx="2"/><rect x="9" y="2" width="6" height="4" rx="1"/><path d="M9 11h6M9 15h4"/>'],
        ['url' => 'planificare', 'label' => 'Planificare', 'icon' => '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/>'],
        ['url' => 'curse', 'label' => 'Curse', 'icon' => '<circle cx="6" cy="19" r="2.5"/><circle cx="18" cy="5" r="2.5"/><path d="M8.5 19H17a3.5 3.5 0 0 0 0-7H7a3.5 3.5 0 0 1 0-7h8.5"/>'],
        ['url' => 'foi-colete', 'label' => 'Foi colete', 'icon' => '<path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/>'],
    ],
    'Flotă' => [
        ['url' => 'vehicule', 'label' => 'Vehicule', 'icon' => '<path d="M2 5h12v11H2zM14 9h4l4 4v3h-8"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="18" r="2"/>'],
    ],
    'Administrare' => [
        ['url' => 'setari', 'label' => 'Setări', 'icon' => '<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/>'],
        ['url' => 'aspect', 'label' => 'Aspect', 'icon' => '<path d="M3 3h8v8H3zM13 3h8v8h-8zM3 13h8v8H3z"/><path d="M13 17h8M17 13v8"/>'],
    ],
];

// Firma (din Setări): logo-ul, dacă e încărcat, altfel numele
$company = service('planService')->settings()['company'];
?>
<aside class="sidebar" id="sidebar">
  <a href="<?= site_url('/') ?>" class="sidebar-brand" title="Panou principal">
    <?php if (($company['logoFile'] ?? '') !== '') : ?>
      <span class="sidebar-logo"><img src="<?= esc(site_url('logo-firma?v=' . $company['logoVersion']), 'attr') ?>" alt="<?= esc($company['name'] ?: 'Logo', 'attr') ?>"></span>
    <?php else : ?>
      <span class="sidebar-mark">TMS</span>
      <?php if (($company['name'] ?? '') !== '') : ?><span class="sidebar-name"><?= esc($company['name']) ?></span><?php endif ?>
    <?php endif ?>
  </a>

  <nav class="sidebar-nav" aria-label="Meniu principal">
    <?php foreach ($menu as $group => $items): ?>
      <?php if ($group !== ''): ?>
        <div class="sidebar-group"><?= esc($group) ?></div>
      <?php endif ?>

      <?php foreach ($items as $item): ?>
        <?php $active = $item['url'] === '/' ? url_is('/') : url_is($item['url'] . '*') ?>
        <a href="<?= site_url($item['url']) ?>"<?= $active ? ' class="active" aria-current="page"' : '' ?>>
          <svg class="icon" viewBox="0 0 24 24"><?= $item['icon'] ?></svg>
          <?= esc($item['label']) ?>
        </a>
      <?php endforeach ?>
    <?php endforeach ?>
  </nav>

  <div class="sidebar-footer">v0.1</div>
</aside>
