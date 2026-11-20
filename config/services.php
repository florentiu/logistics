<?php

return [

    // Serverul de rutare (distanțe și drumuri reale): .env → ROUTING_OSRM_URL
    'osrm' => [
        'url' => env('ROUTING_OSRM_URL', 'http://localhost:5050'),
    ],

    // Innoship (integrarea transportatorilor): adresele API-ului; cheia e a fiecărei firme (Setări)
    'innoship' => [
        'api_url'   => env('INNOSHIP_API_URL', 'https://api.innoship.com'),
        'query_url' => env('INNOSHIP_QUERY_URL', 'https://query.innoship.com'),
    ],

    /*
    |--------------------------------------------------------------------------
    | Third Party Services
    |--------------------------------------------------------------------------
    |
    | This file is for storing the credentials for third party services such
    | as Resend, Postmark, AWS, and more. This file provides the de facto
    | location for this type of information, allowing packages to have
    | a conventional file to locate the various service credentials.
    |
    */

    'postmark' => [
        'key' => env('POSTMARK_API_KEY'),
    ],

    'resend' => [
        'key' => env('RESEND_API_KEY'),
    ],

    'ses' => [
        'key' => env('AWS_ACCESS_KEY_ID'),
        'secret' => env('AWS_SECRET_ACCESS_KEY'),
        'region' => env('AWS_DEFAULT_REGION', 'us-east-1'),
    ],

    'slack' => [
        'notifications' => [
            'bot_user_oauth_token' => env('SLACK_BOT_USER_OAUTH_TOKEN'),
            'channel' => env('SLACK_BOT_USER_DEFAULT_CHANNEL'),
        ],
    ],

];
