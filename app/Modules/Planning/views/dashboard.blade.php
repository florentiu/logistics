@extends('layouts.admin')

@section('content')
<div class="dash" data-module="dashboard">
  @include('partials.attention')

  <div class="kpi-grid" data-ref="kpis"></div>

  <div class="dash-grid">
    <section class="tms-card" data-ref="methods"></section>
    <section class="tms-card" data-ref="zones"></section>
  </div>
</div>
@endsection
