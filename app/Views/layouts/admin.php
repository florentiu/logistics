<!doctype html>
<html lang="ro">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="base-url" content="<?= esc(site_url('/'), 'attr') ?>">
  <title><?= esc($title ?? 'Admin') ?> · TMS</title>
  <?= vite('src/main.js') ?>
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
        <div class="header-right">
          <span class="header-context">Dispecerat Central</span>
          <span class="avatar" title="Administrator">AD</span>
        </div>
      </header>

      <main class="content" id="content">
        <?= $this->renderSection('content') ?>
      </main>
    </div>
  </div>
</body>
</html>
