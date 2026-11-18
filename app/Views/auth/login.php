<!doctype html>
<?php $appearance = service('appearance') ?>
<html lang="ro" data-scheme="<?= esc($appearance->scheme(), 'attr') ?>">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="base-url" content="<?= esc(site_url('/'), 'attr') ?>">
  <title>Autentificare · TMS</title>
  <?= vite('src/main.js') ?>
  <?= $appearance->style() ?>
</head>
<body>
  <main class="auth-page">
    <div class="auth-card">
      <div class="card-body p-4">
        <?php $company = service('planService')->settings()['company'] ?>
        <div class="auth-brand">
          <?php if (($company['logoFile'] ?? '') !== '') : ?>
            <img src="<?= esc(site_url('logo-firma?v=' . $company['logoVersion']), 'attr') ?>" alt="<?= esc($company['name'] ?: 'Logo', 'attr') ?>">
          <?php else : ?>
            <span class="sidebar-mark">TMS</span><?= esc($company['name'] ?? '') ?>
          <?php endif ?>
        </div>
        <h1 class="h5 mb-1">Autentificare</h1>
        <p class="text-body-secondary small mb-4">Intră cu emailul și parola contului tău.</p>

        <?php if (session('error') !== null) : ?>
          <div class="alert alert-danger small" role="alert"><?= esc(session('error')) ?></div>
        <?php elseif (session('errors') !== null) : ?>
          <div class="alert alert-danger small" role="alert">
            <?php foreach ((array) session('errors') as $error) : ?>
              <div><?= esc($error) ?></div>
            <?php endforeach ?>
          </div>
        <?php endif ?>
        <?php if (session('message') !== null) : ?>
          <div class="alert alert-success small" role="alert"><?= esc(session('message')) ?></div>
        <?php endif ?>

        <form action="<?= esc(url_to('login'), 'attr') ?>" method="post">
          <?= csrf_field() ?>

          <div class="mb-3">
            <label class="form-label" for="email">Email</label>
            <input type="email" class="form-control" id="email" name="email" inputmode="email" autocomplete="email" value="<?= esc(old('email') ?? '', 'attr') ?>" required autofocus>
          </div>

          <div class="mb-3">
            <label class="form-label" for="password">Parolă</label>
            <input type="password" class="form-control" id="password" name="password" autocomplete="current-password" required>
          </div>

          <?php if (setting('Auth.sessionConfig')['allowRemembering']) : ?>
            <div class="form-check mb-3">
              <input type="checkbox" class="form-check-input" id="remember" name="remember"<?= old('remember') ? ' checked' : '' ?>>
              <label class="form-check-label" for="remember">Ține-mă minte</label>
            </div>
          <?php endif ?>

          <button type="submit" class="btn btn-primary w-100">Intră în cont</button>
        </form>

        <p class="text-body-secondary small mt-4 mb-0">Nu ai cont? Ți-l face un administrator.</p>
      </div>
    </div>
  </main>
</body>
</html>
