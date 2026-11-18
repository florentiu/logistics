<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<?php $canEdit = auth()->user()?->can('setari.schimba') ?? false ?>
<?php if (! $canEdit) : ?>
  <div class="alert alert-info small">Aspectul îl poate schimba doar un administrator.</div>
<?php endif ?>
<form data-module="appearance" novalidate>
  <fieldset<?= $canEdit ? '' : ' disabled' ?>>
    <div class="appearance-grid">
      <section class="tms-card">
        <header class="tms-card-head"><h2>Tema</h2></header>
        <div class="tms-card-body">
          <div class="theme-list" data-ref="themes"></div>
        </div>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Detalii</h2></header>
        <div class="tms-card-body appearance-fields" data-ref="fields"></div>
      </section>

      <section class="tms-card appearance-sample">
        <header class="tms-card-head"><h2>Cum arată</h2><span class="caps ms-auto">exemplu</span></header>
        <div class="tms-card-body">
          <div class="sample-row">
            <button type="button" class="btn btn-primary btn-sm" tabindex="-1">Confirmă planul</button>
            <button type="button" class="btn btn-outline-secondary btn-sm" tabindex="-1">Anulează mutările</button>
            <span class="phase-pill is-planning"><span>Planificare · <strong>1 h 20 min</strong> până la 19:00</span></span>
          </div>
          <div class="sample-row">
            <span class="badge method-badge method-badge-flota">Mașina proprie</span>
            <span class="badge method-badge method-badge-platforma">Platformă curierat</span>
            <span class="badge method-badge method-badge-curier">Curier</span>
            <span class="badge method-badge method-badge-neplanificat">Neplanificat</span>
          </div>
          <div class="sample-cols">
            <div class="board-col" data-drop="flota">
              <div class="board-col-head">
                <div class="board-col-title"><h2>Flota proprie</h2><span class="board-col-count">23</span></div>
                <div class="board-col-meta">86 de colete · 9,1 m³ · ~3.603 lei</div>
              </div>
              <div class="board-col-body">
                <div class="order-card">
                  <div class="order-card-top"><span class="order-stop">1</span><span class="order-id">CMD-30338</span><span class="order-time">ieri 16:48</span><span class="order-tag is-big">mare</span></div>
                  <div class="order-client">Prima Horeca SRL</div>
                  <div class="order-meta">Slatina, OT · 183 km · 9 colete · 0,6 m³</div>
                </div>
                <div class="order-card">
                  <div class="order-card-top"><span class="order-stop">2</span><span class="order-id">CMD-30334</span><span class="order-time">ieri 17:02</span><span class="order-tag is-way">pe drum</span></div>
                  <div class="order-client">Carpați Trading SRL</div>
                  <div class="order-meta">Slatina, OT · 177 km · 1 colet · 0,1 m³</div>
                </div>
              </div>
            </div>
            <div class="sample-side">
              <label class="form-label small" for="sample-input">Căutare</label>
              <input class="form-control form-control-sm" id="sample-input" value="CMD-30338" tabindex="-1">
              <div class="bar mt-3">
                <div class="bar-label"><span>Volum</span><span>62%</span></div>
                <div class="progress"><div class="progress-bar" style="width:62%"></div></div>
              </div>
              <table class="table tms-table mt-3">
                <thead><tr><th>Metodă</th><th class="num">Comenzi</th></tr></thead>
                <tbody>
                  <tr><td><span class="method-dot method-dot-flota"></span> Flota proprie</td><td class="num">23</td></tr>
                  <tr><td><span class="method-dot method-dot-curier"></span> Curier</td><td class="num">11</td></tr>
                  <tr><td><span class="method-dot method-dot-neplanificat"></span> Neplanificate</td><td class="num">3</td></tr>
                </tbody>
              </table>
            </div>
          </div>
          <div class="sample-stops" data-ref="stops"></div>
        </div>
      </section>
    </div>

    <div class="settings-actions">
      <button type="submit" class="btn btn-primary">Salvează aspectul</button>
      <button type="button" class="btn btn-outline-secondary" data-action="defaults">Aspectul implicit</button>
      <span class="appearance-status caps" data-ref="status"></span>
    </div>
  </fieldset>
</form>
<?= $this->endSection() ?>
