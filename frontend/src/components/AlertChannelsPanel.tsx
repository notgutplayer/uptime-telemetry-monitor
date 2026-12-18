import { useState } from 'react';
import { Bell, Send, Trash2 } from 'lucide-react';
import type { AlertChannel } from '../api/client';

interface AlertChannelsPanelProps {
  channels: AlertChannel[];
  onCreate: (type: 'discord' | 'slack', webhookUrl: string) => Promise<void>;
  onDelete: (id: string) => Promise<void>;
  onSendTest: () => Promise<void>;
}

export function AlertChannelsPanel({ channels, onCreate, onDelete, onSendTest }: AlertChannelsPanelProps) {
  const [type, setType] = useState<'discord' | 'slack'>('discord');
  const [webhookUrl, setWebhookUrl] = useState('');
  const [statusMsg, setStatusMsg] = useState<string | null>(null);

  const handleAdd = async (e: React.FormEvent) => {
    e.preventDefault();
    setStatusMsg(null);
    try {
      await onCreate(type, webhookUrl);
      setWebhookUrl('');
      setStatusMsg('Webhook channel added.');
    } catch (err) {
      setStatusMsg(err instanceof Error ? err.message : 'Failed to add channel');
    }
  };

  const handleTest = async () => {
    setStatusMsg(null);
    await onSendTest();
    setStatusMsg('Test notification dispatched to active channels.');
  };

  return (
    <div className="rounded-xl border border-slate-800 bg-slate-900/60 p-5">
      <div className="mb-4 flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Bell className="h-4 w-4 text-sky-400" />
          <h3 className="text-sm font-semibold text-white">Alert Webhooks (Discord / Slack)</h3>
        </div>
        {channels.length > 0 && (
          <button
            onClick={handleTest}
            className="inline-flex items-center gap-1.5 rounded-lg border border-slate-700 bg-slate-800 px-3 py-1.5 text-xs font-medium text-slate-200 hover:bg-slate-700"
          >
            <Send className="h-3.5 w-3.5" />
            Send Test Alert
          </button>
        )}
      </div>

      <form onSubmit={handleAdd} className="mb-4 flex flex-col gap-2 sm:flex-row">
        <select
          value={type}
          onChange={(e) => setType(e.target.value as 'discord' | 'slack')}
          className="rounded-lg border border-slate-700 bg-slate-950 px-3 py-2 text-xs text-white focus:border-sky-500 focus:outline-none"
        >
          <option value="discord">Discord</option>
          <option value="slack">Slack</option>
        </select>
        <input
          required
          type="url"
          value={webhookUrl}
          onChange={(e) => setWebhookUrl(e.target.value)}
          placeholder="https://discord.com/api/webhooks/..."
          className="flex-1 rounded-lg border border-slate-700 bg-slate-950 px-3 py-2 text-xs text-white focus:border-sky-500 focus:outline-none"
        />
        <button
          type="submit"
          className="rounded-lg bg-sky-500 px-4 py-2 text-xs font-semibold text-slate-950 hover:bg-sky-400"
        >
          Add Channel
        </button>
      </form>

      {statusMsg && <p className="mb-3 text-xs text-sky-400">{statusMsg}</p>}

      {channels.length === 0 ? (
        <p className="text-xs text-slate-500">No webhook channels configured yet.</p>
      ) : (
        <ul className="divide-y divide-slate-800">
          {channels.map((ch) => (
            <li key={ch.id} className="flex items-center justify-between py-2.5 text-xs">
              <div className="flex items-center gap-2 overflow-hidden">
                <span className="rounded bg-slate-800 px-2 py-0.5 font-mono uppercase text-sky-400">
                  {ch.type}
                </span>
                <span className="truncate text-slate-300">{ch.webhookUrl}</span>
              </div>
              <button
                onClick={() => onDelete(ch.id)}
                className="ml-3 text-slate-500 hover:text-rose-400"
                title="Remove channel"
              >
                <Trash2 className="h-4 w-4" />
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
