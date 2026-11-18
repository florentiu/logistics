@extends('layouts.admin')

@section('content')
@php $canEdit = auth()->user()?->can('setari.schimba') ?? false; @endphp
@if (! $canEdit)
  <div class="alert alert-info small">Setările le poate schimba doar un administrator.</div>
@endif
<form data-module="settings" novalidate>
  <fieldset @disabled(! $canEdit)>
    <div class="settings-grid" data-ref="cards"></div>

    <div class="settings-actions">
      <button type="submit" class="btn btn-primary">Salvează</button>
      <button type="button" class="btn btn-outline-secondary" data-action="defaults">Valori implicite</button>
      <button type="button" class="btn btn-outline-danger ms-auto" data-action="reset-demo">Resetează datele demo</button>
    </div>
  </fieldset>
</form>
@endsection
