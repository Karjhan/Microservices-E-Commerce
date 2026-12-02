'use client';

import { useState } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  PERIOD_PRESETS,
  formatRange,
  validateRange,
  type DateRange,
  type PeriodPreset,
} from '@/lib/period';

interface PeriodSelectorProps {
  preset: PeriodPreset;
  range: DateRange;
  onPreset: (preset: Exclude<PeriodPreset, 'custom'>) => void;
  onCustom: (range: DateRange) => void;
}

export function PeriodSelector({ preset, range, onPreset, onCustom }: PeriodSelectorProps) {
  const [editingCustom, setEditingCustom] = useState(preset === 'custom');
  const [draft, setDraft] = useState<DateRange>(range);
  const [error, setError] = useState<string | null>(null);

  const showCustomForm = editingCustom || preset === 'custom';

  const choosePreset = (value: Exclude<PeriodPreset, 'custom'>) => {
    setEditingCustom(false);
    setError(null);
    onPreset(value);
  };

  const openCustom = () => {
    setDraft(range);
    setError(null);
    setEditingCustom(true);
  };

  const apply = (event: React.FormEvent) => {
    event.preventDefault();
    const problem = validateRange(draft);
    setError(problem);
    if (!problem) onCustom(draft);
  };

  return (
    <div className="space-y-3" data-testid="period-selector">
      <div role="group" aria-label="Period" className="flex flex-wrap gap-2">
        {PERIOD_PRESETS.map((p) => (
          <Button
            key={p.value}
            type="button"
            size="sm"
            variant={preset === p.value ? 'default' : 'outline'}
            aria-pressed={preset === p.value}
            onClick={() => choosePreset(p.value)}
          >
            {p.label}
          </Button>
        ))}
        <Button
          type="button"
          size="sm"
          variant={preset === 'custom' ? 'default' : 'outline'}
          aria-pressed={preset === 'custom'}
          aria-expanded={showCustomForm}
          onClick={openCustom}
        >
          Custom
        </Button>
      </div>

      {showCustomForm && (
        <form
          onSubmit={apply}
          className="flex flex-col gap-3 sm:flex-row sm:items-end"
          data-testid="custom-period-form"
        >
          <div className="space-y-1">
            <Label htmlFor="period-from">From</Label>
            <Input
              id="period-from"
              type="date"
              value={draft.from}
              onChange={(e) => setDraft((d) => ({ ...d, from: e.target.value }))}
              className="w-full sm:w-44"
            />
          </div>
          <div className="space-y-1">
            <Label htmlFor="period-to">To</Label>
            <Input
              id="period-to"
              type="date"
              value={draft.to}
              onChange={(e) => setDraft((d) => ({ ...d, to: e.target.value }))}
              className="w-full sm:w-44"
            />
          </div>
          <Button type="submit" size="sm" className="sm:mb-0.5">
            Apply
          </Button>
        </form>
      )}

      {error && (
        <p role="alert" className="text-sm text-destructive" data-testid="period-error">
          {error}
        </p>
      )}

      <p className="text-sm text-muted-foreground" data-testid="period-label">
        Showing {formatRange(range)}
      </p>
    </div>
  );
}
