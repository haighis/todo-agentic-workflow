// mobile.jsx — mobile app surface (goes inside IOSDevice)
// Chat IS home. Other screens: list fallback, weekly review, voice modal.

function MobileApp({ state, dispatch, personality, screen, setScreen, showVoice, setShowVoice, emptyMode }) {
  const tasksById = Object.fromEntries(SEED_TASKS.map(t => [t.id, t]));

  return (
    <div className="app" data-personality={personality}>
      <div className="app-top">
        <div className="app-top-left">
          <div className="app-mark">V</div>
          <div>
            <div className="app-top-title">{screenTitle(screen)}</div>
            <div className="app-top-sub">{dayStr()} · 5 for today</div>
          </div>
        </div>
        <div className="app-top-icons">
          <button className="icon-btn" aria-label="Search"><IconSearch size={18}/></button>
          <button className="icon-btn" aria-label="Settings"><IconSettings size={18}/></button>
        </div>
      </div>

      {screen === 'chat' && <ChatScreen tasksById={tasksById} personality={personality} emptyMode={emptyMode} setShowVoice={setShowVoice}/>}
      {screen === 'list' && <ListScreen emptyMode={emptyMode}/>}
      {screen === 'review' && <ReviewScreen/>}
      {screen === 'inbox' && <InboxScreen/>}

      <MobileTabbar screen={screen} setScreen={setScreen}/>

      {showVoice && <VoiceSheet onClose={() => setShowVoice(false)}/>}
    </div>
  );
}

function screenTitle(s) {
  return { chat: 'Violet', list: 'Today', review: 'This week', inbox: 'Inbox' }[s] || 'Violet';
}

function ChatScreen({ tasksById, personality, emptyMode, setShowVoice }) {
  const convo = emptyMode ? seedEmptyConvo(personality) : seedConvo(personality);
  return (
    <>
      {!emptyMode && <NudgeSection/>}
      <div className="chat-scroll thin-scroll">
        <DateSep>{emptyMode ? 'a fresh start' : 'today'}</DateSep>
        {convo.map(m => m.role === 'agent'
          ? <MessageAgent key={m.id} msg={m} tasksById={tasksById} personality={personality}/>
          : <MessageUser key={m.id} msg={m}/>
        )}
      </div>
      <SuggestRow/>
      <div className="composer">
        <div className="composer-inner">
          <input className="composer-input" placeholder={emptyMode ? "What's on your mind?" : "Reply, or add a task…"}/>
          <button className="composer-btn" aria-label="Voice" onClick={() => setShowVoice(true)}><IconMic size={18}/></button>
          <button className="composer-btn composer-btn--send" aria-label="Send"><IconArrow size={16}/></button>
        </div>
      </div>
    </>
  );
}

function seedEmptyConvo(personality) {
  const lines = {
    journaler: [{ id: 'e1', role: 'agent', lead: "It's quiet here.", body: "Tell me what's on your mind — a list, a goal, a loose thought. I'll sort it with you.", soft: "Or tap the mic and talk." }],
    librarian: [{ id: 'e1', role: 'agent', body: "Nothing yet. Say or type to begin." }],
    collaborator: [{ id: 'e1', role: 'agent', lead: "Blank slate —", body: "love those. What are we working on? Dump everything you're carrying and I'll help sort it." }],
  };
  return lines[personality] || lines.journaler;
}

function ListScreen({ emptyMode }) {
  if (emptyMode) return (
    <div style={{padding: '40px 20px', textAlign: 'center', flex: 1, display: 'flex', flexDirection: 'column', gap: 12, alignItems: 'center', justifyContent: 'center'}}>
      <div style={{fontFamily: 'var(--font-display)', fontStyle: 'italic', fontSize: 28, color: 'var(--clay-500)', textWrap: 'balance'}}>
        Nothing on the books yet.
      </div>
      <div style={{fontSize: 14, color: 'var(--clay-300)', maxWidth: 260}}>
        Tell Violet what you're carrying — or add things one by one, the old-fashioned way.
      </div>
      <button className="btn btn--accent" style={{marginTop: 12}}><IconPlus size={14}/> Add a task</button>
    </div>
  );
  const today = SEED_TASKS.filter(t => t.due === 'Today' || t.overdue);
  const later = SEED_TASKS.filter(t => t.due === 'Tomorrow' || t.due === 'This week' || t.due === 'Next week');
  const done = SEED_TASKS.filter(t => t.done);
  return (
    <div className="list-view thin-scroll" style={{overflow:'auto', flex:1}}>
      <div>
        <div className="list-section-h"><h3>Today</h3><span className="count">{today.length} things</span></div>
        {today.map(t => <TaskRow key={t.id} task={t}/>)}
      </div>
      <div>
        <div className="list-section-h"><h3>Later</h3><span className="count">{later.length} things</span></div>
        {later.map(t => <TaskRow key={t.id} task={t}/>)}
      </div>
      <div>
        <div className="list-section-h"><h3>Done</h3><span className="count">{done.length}</span></div>
        {done.map(t => <TaskRow key={t.id} task={t}/>)}
      </div>
    </div>
  );
}

function TaskRow({ task }) {
  const [done, setDone] = React.useState(task.done);
  return (
    <div className="task-row">
      <button className={"task-inline-check " + (done ? 'done' : '')} onClick={() => setDone(!done)}>
        {done && <IconCheck size={12}/>}
      </button>
      <div className="task-row-body">
        <div className={"task-row-title " + (done ? 'done' : '')}>{task.title}</div>
        <div className="task-row-meta">
          {task.overdue ? <span className="pill pill--danger"><IconClock size={11}/> Overdue</span>
            : <span className="pill"><IconClock size={11}/> {task.due}</span>}
          <span className="pill">{task.project}</span>
          {task.priority === 'high' && <span className="pill pill--accent"><IconFlag size={11}/> High</span>}
        </div>
      </div>
    </div>
  );
}

function ReviewScreen() {
  return (
    <div className="review-screen thin-scroll">
      <div>
        <div className="review-eyebrow">Week 42 · Oct 14 – 20</div>
        <div className="review-title">A <em>quiet</em> week, <br/>mostly.</div>
      </div>
      <div className="review-quote">
        You finished 14 things. Three kept slipping. Before I show you the list — what do you want to remember about this week?
      </div>
      <div className="review-stats">
        <div className="review-stat"><div className="review-stat-n">14</div><div className="review-stat-l">Completed</div></div>
        <div className="review-stat"><div className="review-stat-n"><em>3</em></div><div className="review-stat-l">Kept slipping</div></div>
        <div className="review-stat"><div className="review-stat-n">1</div><div className="review-stat-l">Missed</div></div>
        <div className="review-stat"><div className="review-stat-n">2</div><div className="review-stat-l">Active goals</div></div>
      </div>
      <div className="review-question-card">
        <div className="review-question">What's one thing you want to carry into next week?</div>
        <textarea className="review-question-input" placeholder="Write it in your own words…" defaultValue=""/>
      </div>
      <div className="review-question-card" style={{background:'var(--bg-inset)'}}>
        <div className="review-question" style={{color:'var(--ink-deep)'}}>And what do you want to leave behind?</div>
        <textarea className="review-question-input" placeholder="It's okay to let go."/>
      </div>
      <button className="btn btn--accent" style={{alignSelf: 'stretch', justifyContent:'center', padding: '12px'}}>
        Close the week <IconArrow size={14}/>
      </button>
    </div>
  );
}

function InboxScreen() {
  return (
    <div style={{padding: '20px 22px', flex: 1, overflow:'auto'}}>
      <div style={{fontFamily:'var(--font-display)', fontSize: 24, letterSpacing:'-0.02em', color:'var(--ink-deep)', marginBottom:4}}>Reach me</div>
      <div style={{fontSize: 13, color:'var(--clay-500)', marginBottom: 20, lineHeight:1.5}}>Pick the channels you actually check. Violet will respect quiet hours.</div>

      <div style={{display: 'flex', flexDirection: 'column', gap: 10}}>
        <ChannelRow icon={<IconMail size={16}/>} label="Email" detail="n@example.com" active/>
        <ChannelRow icon={<IconSlack size={16}/>} label="Slack DM" detail="@noor in your workspace" active/>
        <ChannelRow icon={<IconPhone size={16}/>} label="SMS" detail="Set up a number"/>
      </div>

      <div style={{marginTop: 28, fontFamily:'var(--font-body)', fontSize:10.5, fontWeight:600, letterSpacing:'0.12em', textTransform:'uppercase', color:'var(--clay-300)', marginBottom:8}}>Timing</div>
      <div style={{background: '#fff', border: '1px solid var(--border)', borderRadius: 14, padding: 14, display:'flex', flexDirection:'column', gap:10}}>
        <TimingRow label="Morning brief" value="8:30 am, weekdays"/>
        <TimingRow label="Proactive nudges" value="Once a day, afternoon"/>
        <TimingRow label="Weekly review" value="Sunday evening"/>
        <TimingRow label="Quiet hours" value="9 pm – 7 am"/>
      </div>

      <div style={{marginTop: 20, padding: 14, background:'var(--accent-soft, var(--violet-100))', borderRadius: 14, fontSize: 13, lineHeight: 1.5, color:'var(--accent-deep, var(--violet-800))'}}>
        Violet only messages you about your own tasks. She never DMs other people, and she never sends from your account.
      </div>
    </div>
  );
}

function ChannelRow({ icon, label, detail, active }) {
  return (
    <div style={{display:'flex', alignItems:'center', gap: 12, background:'#fff', border:'1px solid var(--border)', borderRadius: 14, padding: 14}}>
      <div style={{width:36, height:36, borderRadius:10, background:'var(--bg-inset)', color:'var(--ink-deep)', display:'flex', alignItems:'center', justifyContent:'center'}}>{icon}</div>
      <div style={{flex:1}}>
        <div style={{fontSize: 14, fontWeight: 500, color:'var(--ink-deep)'}}>{label}</div>
        <div style={{fontSize: 12, color:'var(--clay-300)'}}>{detail}</div>
      </div>
      <Toggle on={active}/>
    </div>
  );
}

function TimingRow({ label, value }) {
  return (
    <div style={{display:'flex', justifyContent:'space-between', alignItems:'center', padding:'4px 0'}}>
      <div style={{fontSize: 13, color:'var(--ink)'}}>{label}</div>
      <div style={{fontSize: 13, color:'var(--clay-500)', fontFamily:'var(--font-display)', fontStyle:'italic'}}>{value}</div>
    </div>
  );
}

function Toggle({ on }) {
  return (
    <div style={{width: 40, height: 24, borderRadius: 999, background: on ? 'var(--accent, var(--violet-600))' : 'var(--stone)', position: 'relative', transition: 'background 120ms'}}>
      <div style={{width: 18, height: 18, borderRadius: 999, background:'#fff', position:'absolute', top: 3, left: on ? 19 : 3, transition: 'left 160ms var(--ease-out)', boxShadow:'0 1px 2px rgba(0,0,0,0.2)'}}/>
    </div>
  );
}

function MobileTabbar({ screen, setScreen }) {
  const items = [
    { k: 'chat', label: 'Chat', icon: <IconChat size={20}/> },
    { k: 'list', label: 'Today', icon: <IconList size={20}/> },
    { k: 'review', label: 'Review', icon: <IconTarget size={20}/> },
    { k: 'inbox', label: 'Reach', icon: <IconBell size={20}/> },
  ];
  return (
    <div className="tabbar">
      {items.map(it => (
        <div key={it.k} className={"tabbar-item " + (screen === it.k ? 'active' : '')} onClick={() => setScreen(it.k)}>
          {it.icon}
          <span>{it.label}</span>
        </div>
      ))}
    </div>
  );
}

function VoiceSheet({ onClose }) {
  const [stage, setStage] = React.useState('listening');
  React.useEffect(() => {
    const t1 = setTimeout(() => setStage('final'), 2400);
    const t2 = setTimeout(() => setStage('parsed'), 3600);
    return () => { clearTimeout(t1); clearTimeout(t2); };
  }, []);

  return (
    <div className="voice-overlay" onClick={onClose}>
      <div className="voice-sheet" onClick={e => e.stopPropagation()}>
        <div className="voice-head">
          <div className="voice-head-label">
            {stage !== 'parsed' && <><span className="voice-head-dot"/> Listening</>}
            {stage === 'parsed' && <>Understood</>}
          </div>
          <button className="icon-btn" onClick={onClose}><IconX size={18}/></button>
        </div>
        <div className="voice-transcript">
          {stage === 'listening' && <><span>Remind me to call Sam</span> <span className="tentative">before Friday about the…</span></>}
          {stage === 'final' && <>Remind me to call Sam before Friday about the investor update.</>}
          {stage === 'parsed' && <>Remind me to call Sam before Friday about the investor update.</>}
        </div>
        {stage !== 'parsed' && (
          <div className="voice-wave">
            {Array.from({length: 24}).map((_, i) => (
              <div key={i} className="voice-wave-bar" style={{animationDelay: `${(i*0.05) % 0.8}s`}}/>
            ))}
          </div>
        )}
        {stage === 'parsed' && (
          <div className="voice-parsed">
            <div className="voice-parsed-h">Violet heard</div>
            <div style={{fontSize: 15, fontWeight: 500, color: 'var(--ink-deep)'}}>Call Sam about the investor update</div>
            <div style={{display:'flex', gap: 6, flexWrap:'wrap'}}>
              <span className="pill pill--accent"><IconClock size={11}/> By Friday</span>
              <span className="pill">Work</span>
              <span className="pill"><IconBell size={11}/> Reminder set</span>
            </div>
          </div>
        )}
        <div className="voice-actions">
          <button className="btn btn--ghost" onClick={onClose}>Cancel</button>
          <button className="btn btn--accent" onClick={onClose}>
            {stage === 'parsed' ? <>Add it <IconCheck size={14}/></> : <>Keep going</>}
          </button>
        </div>
      </div>
    </div>
  );
}

Object.assign(window, { MobileApp, VoiceSheet });
