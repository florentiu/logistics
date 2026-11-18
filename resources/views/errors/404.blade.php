@extends('errors.layout')

@section('code', '404')
@section('title', 'Nu am găsit pagina')
@section('message', $exception?->getMessage() ?: 'Adresa nu există sau a fost mutată.')
