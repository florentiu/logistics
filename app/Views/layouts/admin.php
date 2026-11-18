<!doctype html>
<?php $appearance = service('appearance') ?>
<html lang="ro" data-scheme="<?= esc($appearance->scheme(), 'attr') ?>">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="base-url" content="<?= esc(site_url('/'), 'attr') ?>">
  <meta name="csrf-token" content="<?= esc(csrf_hash(), 'attr') ?>">
  <title><?= esc($title ?? 'Admin') ?> · TMS</title>
  <?= vite('src/main.js') ?>
  <?= $appearance->style() ?>
</head>
<body>
  <div class="layout">
    <?= $this->include('partials/sidebar') ?>

    <div class="backdrop" id="backdrop"></div>

    <div class="main">
      <header class="header">
        <button type="button" class="btn menu-btn" id="menuBtn" aria-label="Deschide meniul">
          <svg class="icon" viewBox="0 0 24 24"><path d="M4 6h16M4 12h16M4 18h16"/></svg>
        </button>
        <h1 class="header-title"><?= esc($title ?? '') ?></h1>
        <?php
        $user  = auth()->user();
        $name  = $user ? ($user->username ?: $user->email) : '';
        $role  = $user && $user->inGroup('admin') ? 'Administrator' : 'Dispecer';
        $parts = preg_split('/[\s._@-]+/u', (string) $name, -1, PREG_SPLIT_NO_EMPTY);
        $initials = mb_strtoupper(mb_substr($parts[0] ?? '?', 0, 1) . mb_substr($parts[1] ?? '', 0, 1));
        ?>
        <div class="header-right">
          <span class="header-user"><strong><?= esc($name) ?></strong><span class="caps"><?= esc($role) ?></span></span>
          <span class="avatar" title="<?= esc("{$name} · {$role}", 'attr') ?>"><?= esc($initials) ?></span>
          <a class="btn btn-sm btn-outline-secondary header-logout" href="<?= esc(url_to('logout'), 'attr') ?>">Ieșire</a>
        </div>
      </header>

      <main class="content" id="content" tabindex="-1">
        <?= $this->renderSection('content') ?>
      </main>
    </div>
  </div>
</body>
</html>
