@extends('errors.layout')

@section('code', '403')
@section('title', 'Nu ai acces')
@section('message', $exception?->getMessage() ?: 'Pagina asta e doar pentru administrator.')
