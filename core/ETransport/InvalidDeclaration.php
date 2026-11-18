<?php

namespace Tms\ETransport;

/** Declarația nu trece de schema ANAF (de obicei: lipsesc datele firmei). */
final class InvalidDeclaration extends DeclarationException
{
    /** @param list<string> $errors erorile de schemă */
    public static function for(ETransport $eTransport, array $errors): self
    {
        $missing = $eTransport->missingCompanyData();

        return new self($missing
            ? 'Completează în Setări: ' . implode(', ', $missing) . '.'
            : "Declarația nu respectă schema ANAF:\n- " . implode("\n- ", $errors));
    }
}
