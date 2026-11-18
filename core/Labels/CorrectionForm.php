<?php

namespace Tms\Labels;

/** Corecturile trimise din formularul unei foi, curățate și verificate. */
final readonly class CorrectionForm
{
    private const MAX_LENGTH = 150;

    /**
     * @param array<string, string> $values câmp → valoare curățată (doar câmpurile cunoscute)
     * @param array<string, string> $errors câmp → ce nu e în regulă
     */
    private function __construct(public array $values, public array $errors)
    {
    }

    /** @param array<string, mixed> $input câmp → valoare, cum vine din formular */
    public static function submit(array $input): self
    {
        $values = [];
        $errors = [];
        foreach (LabelField::cases() as $field) {
            if (! array_key_exists($field->value, $input)) {
                continue;
            }
            $value = mb_substr(trim((string) $input[$field->value]), 0, self::MAX_LENGTH);
            $error = $field->error($value);
            if ($error !== null) {
                $errors[$field->value] = $error;
            }
            $values[$field->value] = $value;
        }

        return new self($values, $errors);
    }

    public function isValid(): bool
    {
        return ! $this->errors;
    }
}
