import { SendRoundedIcon, SupportAgentRoundedIcon } from "../icons";
import { Box, Button, Card, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from "@mui/material";
import { useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";
import { DetailHeader } from "./shared";

interface TicketMessage { author: string; text: string; admin: boolean }

export function SupportScreen({ state, onBack }: { state: AppState; onBack: () => void }) {
  const [title, setTitle] = useState("");
  const [message, setMessage] = useState("");
  const [ticket, setTicket] = useState<{ id: number; title: string; blocked: boolean; messages: TicketMessage[] } | null>(null);
  const [reply, setReply] = useState("");

  async function openTicket(id: number) {
    const result = await call("ticket", { ticketId: id });
    setTicket({ id, title: String(result.title ?? ""), blocked: Boolean(result.blocked), messages: (result.messages as TicketMessage[] | undefined) ?? [] });
  }

  return (
    <Stack spacing={2.5}>
      <DetailHeader title={t(state, "Поддержка", "Support")} subtitle={t(state, "Обращения и помощь Paradise", "Paradise tickets and help")} backLabel={t(state, "Назад в раздел «Ещё»", "Back to More")} onBack={onBack} />
      <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", md: "minmax(320px, .82fr) minmax(420px, 1.18fr)" }, gap: 2 }}>
        <Card sx={{ p: 2.5, alignSelf: "start" }}>
          <Stack direction="row" spacing={1.5} sx={{ alignItems: "center", mb: 2 }}>
            <Box sx={{ width: 48, height: 48, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-primary-container)", color: "primary.main" }}><SupportAgentRoundedIcon /></Box>
            <Box><Typography variant="h6">{t(state, "Новое обращение", "New ticket")}</Typography><Typography variant="body2" color="text.secondary">{state.account.tickets}</Typography></Box>
          </Stack>
          <Stack spacing={1.5}>
            <TextField label={t(state, "Тема", "Subject")} value={title} onChange={(event) => setTitle(event.target.value)} />
            <TextField label={t(state, "Сообщение", "Message")} value={message} onChange={(event) => setMessage(event.target.value)} multiline minRows={5} />
            <Button variant="contained" startIcon={<SendRoundedIcon />} disabled={!title.trim() || !message.trim()} onClick={async () => { await call("createTicket", { title, message }); setTitle(""); setMessage(""); }}>{t(state, "Создать обращение", "Create ticket")}</Button>
          </Stack>
        </Card>
        <Card sx={{ p: 2.5 }}>
          <Typography variant="h6">{t(state, "Мои обращения", "My tickets")}</Typography>
          <Stack spacing={1} sx={{ mt: 1.5 }}>
            {state.tickets.map((item) => (
              <Button key={item.id} variant="text" onClick={() => void openTicket(item.id)} sx={{ justifyContent: "space-between", textAlign: "left", px: 1.5, py: 1.25, borderRadius: "2px", color: "text.primary" }}>
                <span>{item.title}</span><Typography component="span" variant="body2" color="text.secondary">{item.status} · {item.messages}</Typography>
              </Button>
            ))}
            {!state.tickets.length && <Typography color="text.secondary" sx={{ py: 4, textAlign: "center" }}>{t(state, "Обращений пока нет", "No tickets yet")}</Typography>}
          </Stack>
        </Card>
      </Box>
      <Dialog open={ticket !== null} onClose={() => setTicket(null)} fullWidth maxWidth="sm">
        <DialogTitle>{ticket?.title}</DialogTitle>
        <DialogContent><Stack spacing={1} sx={{ mt: 1 }}>{ticket?.messages.map((item, index) => <Card key={index} sx={{ p: 1.5, ml: item.admin ? 0 : 5, bgcolor: item.admin ? "background.paper" : "var(--paradise-primary-container)" }}><Typography variant="caption" color="primary">{item.author}</Typography><Typography>{item.text}</Typography></Card>)}{!ticket?.blocked && <TextField label={t(state, "Ответить", "Reply")} value={reply} onChange={(event) => setReply(event.target.value)} multiline minRows={2} />}</Stack></DialogContent>
        <DialogActions><Button onClick={() => setTicket(null)}>{t(state, "Закрыть", "Close")}</Button>{ticket && !ticket.blocked && <Button variant="contained" disabled={!reply.trim()} onClick={async () => { await call("replyTicket", { ticketId: ticket.id, message: reply }); setReply(""); await openTicket(ticket.id); }}>{t(state, "Отправить", "Send")}</Button>}</DialogActions>
      </Dialog>
    </Stack>
  );
}
