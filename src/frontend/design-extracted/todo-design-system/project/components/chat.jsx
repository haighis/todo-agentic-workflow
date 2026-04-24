// chat.jsx — shared chat rendering (agent messages, user bubbles, inline tasks, goal plans)

function MessageAgent({ msg, tasksById, personality }) {
  return (
    <div className="bubble-agent">
      <div className="bubble-agent-mark">V</div>
      <div className="bubble-agent-body">
        <div className="bubble-agent-name">Violet</div>
        <div className="bubble-agent-text">
          {msg.lead && <><strong style={{fontWeight: 500}}>{msg.lead}</strong>{' '}</>}
          {msg.body}
          {msg.soft && <span className="soft"> {msg.soft}</span>}
        </div>
        {msg.tasks && msg.tasks.length > 0 && (
          <div style={{display:'flex', flexDirection:'column', gap:8, marginTop:12}}>
            {msg.tasks.map(id => {
              const t = id === 'new-dad'
                ? { id, title: 'Call dad', project: 'Life', due: 'Saturday', priority: 'med', done: false }
                : tasksById[id];
              return t ? <TaskInline key={id} task={t} /> : null;
            })}
          </div>
        )}
        {msg.goalPlan && <GoalPlanCard />}
      </div>
    </div>
  );
}

function MessageUser({ msg }) {
  return <div className="bubble-user">{msg.text}</div>;
}

function TaskInline({ task, compact = false }) {
  const [done, setDone] = React.useState(task.done);
  const duePill = task.overdue
    ? <span className="pill pill--danger"><IconClock size={11}/> Overdue</span>
    : <span className="pill"><IconClock size={11}/> {task.due}</span>;
  return (
    <div className="task-inline">
      <div className="task-inline-top">
        <button className={"task-inline-check " + (done ? 'done' : '')} onClick={() => setDone(!done)} aria-label="Complete">
          {done && <IconCheck size={12}/>}
        </button>
        <div className="task-inline-title" style={done ? {textDecoration: 'line-through', color: 'var(--clay-300)'} : {}}>
          {task.title}
        </div>
      </div>
      {!compact && (
        <div className="task-inline-meta">
          {duePill}
          <span className="pill">{task.project}</span>
          {task.priority === 'high' && <span className="pill pill--accent"><IconFlag size={11}/> High</span>}
          {task.deferCount >= 3 && <span className="pill pill--danger">Deferred {task.deferCount}×</span>}
        </div>
      )}
    </div>
  );
}

function GoalPlanCard() {
  return (
    <div style={{
      marginTop: 12,
      background: '#fff',
      border: '1px solid var(--border)',
      borderRadius: 16,
      padding: '14px 16px',
      boxShadow: 'var(--shadow-paper-sm)',
    }}>
      <div style={{display:'flex', alignItems:'baseline', justifyContent:'space-between', marginBottom: 10}}>
        <div>
          <div style={{fontSize: 10, fontWeight: 600, letterSpacing: '0.12em', textTransform: 'uppercase', color: 'var(--clay-300)'}}>
            A proposed plan
          </div>
          <div style={{fontFamily: 'var(--font-display)', fontSize: 18, fontWeight: 500, color: 'var(--ink-deep)', letterSpacing: '-0.01em', marginTop: 2}}>
            {GOAL_PLAN.title}
          </div>
        </div>
        <span className="pill pill--accent">12 tasks</span>
      </div>
      <div style={{display:'flex', flexDirection: 'column', gap: 10}}>
        {GOAL_PLAN.weeks.map((w, i) => (
          <div key={i} style={{display: 'grid', gridTemplateColumns: '72px 1fr', gap: 10, paddingTop: i ? 10 : 0, borderTop: i ? '1px solid var(--border)' : 'none'}}>
            <div>
              <div style={{fontFamily: 'var(--font-display)', fontStyle: 'italic', fontSize: 14, color: 'var(--accent, var(--violet-600))', fontWeight: 500}}>
                {w.label}
              </div>
              <div style={{fontSize: 10.5, color: 'var(--clay-300)', letterSpacing: '0.04em', marginTop: 2}}>
                {w.theme}
              </div>
            </div>
            <ul style={{margin: 0, padding: 0, listStyle: 'none', display: 'flex', flexDirection: 'column', gap: 4}}>
              {w.items.map((it, j) => (
                <li key={j} style={{fontSize: 13, color: 'var(--ink)', lineHeight: 1.4, display: 'flex', gap: 8}}>
                  <span style={{color: 'var(--clay-300)', flexShrink: 0}}>·</span>
                  <span>{it}</span>
                </li>
              ))}
            </ul>
          </div>
        ))}
      </div>
      <div style={{display:'flex', gap: 8, marginTop: 12}}>
        <button className="btn btn--accent" style={{flex: 1, justifyContent: 'center'}}>Accept plan</button>
        <button className="btn btn--ghost">Tweak</button>
      </div>
    </div>
  );
}

function DateSep({ children }) {
  return <div className="date-sep">— {children} —</div>;
}

function SuggestRow({ onPick }) {
  return (
    <div className="suggest-row">
      {SUGGESTIONS.map((s, i) => (
        <button key={i} className="suggest-chip" onClick={() => onPick && onPick(s)}>
          <IconSpark size={13}/> {s}
        </button>
      ))}
    </div>
  );
}

function NudgeSection() {
  return (
    <div className="nudge-section">
      <div className="nudge-section-h">
        <h4>For you · this morning</h4>
      </div>
      <div className="nudge-scroll thin-scroll">
        {NUDGES.map((n, i) => (
          <div key={i} className={"nudge-card" + (i === 0 ? ' nudge-card--tinted' : '')}>
            <div className="nudge-card-label">{n.label}</div>
            <div className="nudge-card-title">{n.title}</div>
            <div className="nudge-card-body">{n.body}</div>
            <div className="nudge-card-foot">
              <button className="nudge-card-btn nudge-card-btn--primary">{n.action}</button>
              <button className="nudge-card-btn">Later</button>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}

Object.assign(window, { MessageAgent, MessageUser, TaskInline, GoalPlanCard, DateSep, SuggestRow, NudgeSection });
