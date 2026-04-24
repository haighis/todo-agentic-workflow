// desktop.jsx — desktop surface (goes inside ChromeWindow)
// 3-column layout: nav / main / right rail. Main is chat-primary.

function DesktopApp({ personality, emptyMode, setShowVoice, screen, setScreen }) {
  const tasksById = Object.fromEntries(SEED_TASKS.map(t => [t.id, t]));
  return (
    <div className="desk" data-personality={personality}>
      <DeskSide screen={screen} setScreen={setScreen}/>
      <div className="desk-main">
        {screen === 'chat' && <DeskChat tasksById={tasksById} personality={personality} emptyMode={emptyMode} setShowVoice={setShowVoice}/>}
        {screen === 'list' && <DeskList emptyMode={emptyMode}/>}
        {screen === 'review' && <DeskReview/>}
      </div>
      <DeskRail screen={screen}/>
    </div>
  );
}

function DeskSide({ screen, setScreen }) {
  return (
    <div className="desk-side thin-scroll">
      <div className="desk-side-brand">
        <div className="app-mark" style={{width: 30, height: 30, fontSize: 17}}>V</div>
        <div className="desk-side-brand-name">Violet</div>
      </div>
      <div className="desk-side-group-label">Today</div>
      <div className={"desk-side-item " + (screen === 'chat' ? 'active' : '')} onClick={() => setScreen('chat')}>
        <IconChat size={16}/> <span>Chat with Violet</span> <span className="count">2 new</span>
      </div>
      <div className={"desk-side-item " + (screen === 'list' ? 'active' : '')} onClick={() => setScreen('list')}>
        <IconList size={16}/> <span>Today's list</span> <span className="count">5</span>
      </div>
      <div className="desk-side-item">
        <IconInbox size={16}/> <span>Unscheduled</span> <span className="count">8</span>
      </div>

      <div className="desk-side-group-label">The week</div>
      <div className={"desk-side-item " + (screen === 'review' ? 'active' : '')} onClick={() => setScreen('review')}>
        <IconTarget size={16}/> <span>Weekly review</span>
      </div>
      <div className="desk-side-item">
        <IconCalendar size={16}/> <span>Planned</span> <span className="count">12</span>
      </div>

      <div className="desk-side-group-label">Goals</div>
      <div className="desk-side-item">
        <span style={{width: 10, height: 10, borderRadius: '50%', background: 'var(--accent, var(--violet-600))', flexShrink: 0}}/>
        <span>Launch the product</span>
      </div>
      <div className="desk-side-item">
        <span style={{width: 10, height: 10, borderRadius: '50%', background: 'oklch(62% 0.110 40)', flexShrink: 0}}/>
        <span>Read 20 books</span>
      </div>
      <div className="desk-side-item">
        <span style={{width: 10, height: 10, borderRadius: '50%', background: 'oklch(55% 0.065 140)', flexShrink: 0}}/>
        <span>Walk daily</span>
      </div>

      <div style={{marginTop:'auto', paddingTop:16, borderTop:'1px solid var(--border)', display:'flex', alignItems:'center', gap:10}}>
        <div style={{width:28, height:28, borderRadius:'50%', background:'oklch(72% 0.06 40)', color:'#fff', display:'flex', alignItems:'center', justifyContent:'center', fontWeight: 600, fontSize: 12}}>N</div>
        <div style={{flex:1}}>
          <div style={{fontSize:12.5, fontWeight:500, color:'var(--ink-deep)'}}>Noor</div>
          <div style={{fontSize:11, color:'var(--clay-300)'}}>Signed in with Google</div>
        </div>
        <button className="icon-btn" style={{width:28, height:28}}><IconSettings size={14}/></button>
      </div>
    </div>
  );
}

function DeskChat({ tasksById, personality, emptyMode, setShowVoice }) {
  const convo = emptyMode
    ? [{ id: 'e1', role: 'agent', lead: "It's quiet here.", body: "Tell me what's on your mind — a list, a goal, a loose thought. I'll sort it with you.", soft: "Or start by telling me what this week is really about." }]
    : seedConvo(personality);
  return (
    <>
      <div className="desk-main-top">
        <div>
          <div className="desk-main-eyebrow">{dayStr()} · {emptyMode ? 'a fresh start' : 'good morning, Noor'}</div>
          <div className="desk-main-title">
            {emptyMode ? <>Where would you like to <em>begin</em>?</> : <>Five things, and a <em>question</em> for you.</>}
          </div>
        </div>
        <div style={{display:'flex', gap:8}}>
          <button className="btn btn--ghost"><IconRefresh size={14}/> New thread</button>
        </div>
      </div>

      <div className="desk-chat-scroll thin-scroll">
        {convo.map(m => m.role === 'agent'
          ? <MessageAgent key={m.id} msg={m} tasksById={tasksById} personality={personality}/>
          : <MessageUser key={m.id} msg={m}/>
        )}
      </div>

      <SuggestRow/>

      <div className="desk-composer">
        <div className="desk-composer-inner">
          <textarea className="desk-composer-input" rows={1} placeholder={emptyMode ? "What are you carrying? Dump it all — I'll sort it with you." : "Say anything — add a task, ask what's next, or sketch a goal…"}/>
          <div className="desk-composer-row">
            <div className="desk-composer-hint"><span className="kbd">⏎</span> to send · <span className="kbd">⇧⏎</span> new line</div>
            <div className="desk-composer-actions">
              <button className="btn btn--ghost" onClick={() => setShowVoice(true)}><IconMic size={14}/> Voice</button>
              <button className="btn btn--accent"><IconSend size={14}/> Send</button>
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

function DeskList({ emptyMode }) {
  if (emptyMode) return (
    <div style={{padding: '80px 60px', display:'flex', flexDirection:'column', alignItems:'center', gap:16, textAlign:'center'}}>
      <div style={{fontFamily:'var(--font-display)', fontStyle:'italic', fontSize: 36, color:'var(--clay-500)', letterSpacing:'-0.01em'}}>
        Nothing on the books yet.
      </div>
      <div style={{maxWidth: 400, color:'var(--clay-500)', fontSize: 15, lineHeight: 1.5}}>
        Tell Violet what you're carrying — or add things one by one, the old-fashioned way.
      </div>
      <div style={{display:'flex', gap:8, marginTop: 10}}>
        <button className="btn btn--accent"><IconPlus size={14}/> Add a task</button>
        <button className="btn btn--ghost"><IconChat size={14}/> Chat instead</button>
      </div>
    </div>
  );
  const today = SEED_TASKS.filter(t => t.due === 'Today' || t.overdue);
  const later = SEED_TASKS.filter(t => t.due === 'Tomorrow' || t.due === 'This week' || t.due === 'Next week');
  const done = SEED_TASKS.filter(t => t.done);
  return (
    <div style={{padding: '20px 40px 40px', overflow:'auto'}} className="thin-scroll">
      <div className="desk-main-eyebrow" style={{marginBottom: 4}}>Classic view · no chat</div>
      <div className="desk-main-title" style={{marginBottom: 24}}>Today's <em>list</em></div>

      <DeskListSection title="Today" count={today.length} tasks={today}/>
      <DeskListSection title="Later" count={later.length} tasks={later}/>
      <DeskListSection title="Done" count={done.length} tasks={done}/>
    </div>
  );
}

function DeskListSection({ title, count, tasks }) {
  return (
    <div style={{marginBottom: 28}}>
      <div className="list-section-h" style={{marginBottom: 4}}>
        <h3>{title}</h3><span className="count">{count} {count === 1 ? 'thing' : 'things'}</span>
      </div>
      {tasks.map(t => <TaskRow key={t.id} task={t}/>)}
    </div>
  );
}

function DeskReview() {
  return (
    <div style={{padding: '28px 40px 40px', overflow:'auto', display:'flex', flexDirection:'column', gap: 24, maxWidth: 680}} className="thin-scroll">
      <div>
        <div className="review-eyebrow">Week 42 · Oct 14 – 20</div>
        <div className="review-title" style={{fontSize: 48}}>A <em>quiet</em> week, mostly.</div>
      </div>
      <div className="review-quote" style={{fontSize: 20}}>
        You finished 14 things. Three kept slipping. Before I show you the list — what do you want to remember about this week?
      </div>
      <div className="review-stats" style={{gridTemplateColumns: 'repeat(4, 1fr)'}}>
        <div className="review-stat"><div className="review-stat-n">14</div><div className="review-stat-l">Completed</div></div>
        <div className="review-stat"><div className="review-stat-n"><em>3</em></div><div className="review-stat-l">Kept slipping</div></div>
        <div className="review-stat"><div className="review-stat-n">1</div><div className="review-stat-l">Missed</div></div>
        <div className="review-stat"><div className="review-stat-n">2</div><div className="review-stat-l">Active goals</div></div>
      </div>
      <div className="review-question-card">
        <div className="review-question">What's one thing you want to carry into next week?</div>
        <textarea className="review-question-input" placeholder="Write it in your own words…"/>
      </div>
      <div className="review-question-card" style={{background:'var(--bg-inset)'}}>
        <div className="review-question" style={{color:'var(--ink-deep)'}}>And what do you want to leave behind?</div>
        <textarea className="review-question-input" placeholder="It's okay to let go."/>
      </div>
      <button className="btn btn--accent" style={{alignSelf:'flex-start', padding:'12px 20px'}}>Close the week <IconArrow size={14}/></button>
    </div>
  );
}

function DeskRail({ screen }) {
  if (screen === 'review') return (
    <div className="desk-rail thin-scroll">
      <div>
        <div className="desk-rail-h">Streaks & wins</div>
        <div className="rail-card rail-card--tinted">
          <div className="rail-card-title">5-day walking streak</div>
          <div className="rail-card-body">The longest one this quarter. Nice.</div>
        </div>
      </div>
      <div>
        <div className="desk-rail-h">What slipped</div>
        <div className="rail-card">
          <div className="rail-card-title">Investor update</div>
          <div className="rail-card-body">Deferred 3× this week. Tuesday it keeps landing; we keep moving it.</div>
        </div>
        <div className="rail-card" style={{marginTop:10}}>
          <div className="rail-card-title">Dentist appointment</div>
          <div className="rail-card-body">Open for 11 days. Let's pick a week and commit.</div>
        </div>
      </div>
    </div>
  );
  return (
    <div className="desk-rail thin-scroll">
      <div>
        <div className="desk-rail-h">For you · this morning</div>
        <div className="rail-card rail-card--tinted">
          <div className="nudge-card-label">Stale</div>
          <div className="rail-card-title">Investor update</div>
          <div className="rail-card-body">You've deferred this 3 times. Do it first, or move it out of today.</div>
          <div style={{display:'flex', gap:6, marginTop: 4}}>
            <button className="btn btn--primary" style={{padding:'6px 12px', fontSize: 12}}>Do it first</button>
            <button className="btn btn--ghost" style={{padding:'6px 12px', fontSize: 12}}>Move it</button>
          </div>
        </div>
        <div className="rail-card" style={{marginTop: 10}}>
          <div className="nudge-card-label">Piling up</div>
          <div className="rail-card-title">5 unread in Inbox</div>
          <div className="rail-card-body">Tuesday gets heavier if you leave these.</div>
        </div>
      </div>

      <div>
        <div className="desk-rail-h">Active goal</div>
        <div className="rail-card">
          <div style={{display:'flex', alignItems:'center', gap: 8, marginBottom: 4}}>
            <span style={{width: 10, height: 10, borderRadius: '50%', background: 'var(--accent, var(--violet-600))'}}/>
            <div className="rail-card-title" style={{fontSize: 15}}>Launch the product</div>
          </div>
          <div className="rail-card-body" style={{fontSize: 12}}>Week 1 of 4 — Finalize the core</div>
          <div style={{height: 6, background: 'var(--bg-inset)', borderRadius: 999, overflow:'hidden', marginTop: 6}}>
            <div style={{width:'22%', height:'100%', background:'var(--accent, var(--violet-600))'}}/>
          </div>
          <div style={{fontSize: 11, color:'var(--clay-300)', marginTop: 6, display:'flex', justifyContent:'space-between'}}>
            <span>3 of 12 done</span><span>Nov 18</span>
          </div>
        </div>
      </div>

      <div>
        <div className="desk-rail-h">Reach me</div>
        <div className="rail-card" style={{padding: '10px 12px', gap: 4}}>
          <div style={{display:'flex', alignItems:'center', gap:10, padding:'6px 0', fontSize: 13}}>
            <IconMail size={14}/> <span style={{flex:1}}>Email</span> <span style={{fontSize:11, color:'var(--accent, var(--violet-600))'}}>on</span>
          </div>
          <div style={{display:'flex', alignItems:'center', gap:10, padding:'6px 0', borderTop:'1px solid var(--border)', fontSize: 13}}>
            <IconSlack size={14}/> <span style={{flex:1}}>Slack DM</span> <span style={{fontSize:11, color:'var(--accent, var(--violet-600))'}}>on</span>
          </div>
          <div style={{display:'flex', alignItems:'center', gap:10, padding:'6px 0', borderTop:'1px solid var(--border)', fontSize: 13}}>
            <IconPhone size={14}/> <span style={{flex:1}}>SMS</span> <span style={{fontSize:11, color:'var(--clay-300)'}}>off</span>
          </div>
        </div>
      </div>
    </div>
  );
}

Object.assign(window, { DesktopApp });
