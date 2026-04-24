// data.jsx — tasks, agent scripts, conversation seeds
// Persisted-ish state via window; not localStorage (keeps refresh simple for design review)

const SEED_TASKS = [
  { id: 't1', title: 'Draft the investor update', project: 'Work', due: 'Today', priority: 'high', done: false, deferCount: 3, note: "You've deferred this three times." },
  { id: 't2', title: 'Pick a dentist and book an appointment', project: 'Life', due: 'Today', priority: 'med', done: false, deferCount: 0 },
  { id: 't3', title: 'Read the Kearney memo on pricing', project: 'Work', due: 'Today', priority: 'low', done: false, deferCount: 0 },
  { id: 't4', title: 'Reply to Maya about the weekend', project: 'Life', due: 'Tomorrow', priority: 'med', done: false, deferCount: 0 },
  { id: 't5', title: 'Expense the SF trip receipts', project: 'Work', due: 'Overdue', priority: 'med', done: false, deferCount: 1, overdue: true },
  { id: 't6', title: 'Outline the Q3 launch narrative', project: 'Launch', due: 'This week', priority: 'high', done: false, deferCount: 0 },
  { id: 't7', title: 'Ship the new onboarding flow', project: 'Launch', due: 'Next week', priority: 'high', done: false, deferCount: 0 },
  { id: 't8', title: 'Morning walk', project: 'Life', due: 'Today', priority: 'low', done: true, deferCount: 0 },
  { id: 't9', title: 'Finish the Tuesday journal entry', project: 'Life', due: 'Yesterday', priority: 'low', done: true, deferCount: 0 },
];

// Agent personalities — the same moment, three voices.
const AGENT_LINES = {
  journaler: {
    greeting: (name) => ({
      lead: `Good morning, ${name}.`,
      body: "Before we start — what would make today feel quietly successful?",
      soft: "Take your time. I'll wait.",
    }),
    acknowledge: (t) => ({ lead: "Got it.", body: `I've written down — ${t}. Does it belong to anything you're already working on?` }),
    nudge: () => ({ lead: "One small thing.", body: "The investor update has drifted past you three times this week. Would you like to sit with it first, or decide it isn't for today?" }),
    review: () => ({ lead: "A quiet week, mostly.", body: "You finished 14 things. Three kept slipping. Before I show you the list — what do you want to remember about this week?" }),
  },
  librarian: {
    greeting: (name) => ({
      lead: `${name}. ${dayStr()}.`,
      body: "5 for today, 1 overdue.",
      soft: "Say the word.",
    }),
    acknowledge: (t) => ({ lead: "Added.", body: t }),
    nudge: () => ({ lead: "Investor update — deferred 3×.", body: "Keep, reschedule, or drop?" }),
    review: () => ({ lead: "Week in review.", body: "14 done. 3 deferred. 1 missed." }),
  },
  collaborator: {
    greeting: (name) => ({
      lead: `Morning, ${name} —`,
      body: "we've got a full plate today but it's all within reach. Want to walk through it together, or jump straight to the first thing?",
      soft: "",
    }),
    acknowledge: (t) => ({ lead: "Perfect, logged —", body: `"${t}". Want me to tack on a due date, or leave it floating?` }),
    nudge: () => ({ lead: "Hey — quick flag.", body: "That investor update? It's slipped three times. Let's either knock it out before noon or move it out of today's plan. Your call." }),
    review: () => ({ lead: "Okay, the week in one look:", body: "14 done, 3 kept slipping, 1 we missed. Not bad. Want to celebrate the wins first, or deal with the stragglers?" }),
  },
};

function dayStr() {
  const days = ['Sun','Mon','Tue','Wed','Thu','Fri','Sat'];
  const months = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];
  const d = new Date();
  return `${days[d.getDay()]}, ${months[d.getMonth()]} ${d.getDate()}`;
}

// Seed conversation used by Chat surface
function seedConvo(personality = 'journaler') {
  const a = AGENT_LINES[personality];
  if (personality === 'journaler') {
    return [
      { id: 'm1', role: 'agent', ...a.greeting('Noor') },
      { id: 'm2', role: 'agent', lead: null, body: "Yesterday we said the investor update mattered most. I've put it near the top.", soft: "", tasks: ['t1'] },
      { id: 'm3', role: 'user', text: "I want to launch the product next month. Where do I even start?" },
      { id: 'm4', role: 'agent', lead: 'Okay — let\'s think about it.', body: "If next month is the launch, the next four weeks probably look like this. You can change any of it.", soft: "", goalPlan: true },
      { id: 'm5', role: 'user', text: "Add: call dad this weekend" },
      { id: 'm6', role: 'agent', lead: "Done.", body: "I set it to Saturday, no particular time. Want a reminder when the morning gets quiet?", tasks: ['new-dad'] },
    ];
  }
  if (personality === 'librarian') {
    return [
      { id: 'm1', role: 'agent', ...a.greeting('Noor') },
      { id: 'm2', role: 'agent', body: "Priority: investor update.", tasks: ['t1'] },
      { id: 'm3', role: 'user', text: "launch product next month — plan it" },
      { id: 'm4', role: 'agent', lead: "Plan drafted.", body: "4 weeks. 12 tasks. Adjust as needed.", goalPlan: true },
      { id: 'm5', role: 'user', text: "Add: call dad this weekend" },
      { id: 'm6', role: 'agent', lead: "Added.", body: "Saturday.", tasks: ['new-dad'] },
    ];
  }
  // collaborator
  return [
    { id: 'm1', role: 'agent', ...a.greeting('Noor') },
    { id: 'm2', role: 'agent', body: "I put the investor update up top — you mentioned it yesterday.", tasks: ['t1'] },
    { id: 'm3', role: 'user', text: "I want to launch the product next month. Where do I even start?" },
    { id: 'm4', role: 'agent', lead: "Okay, let's break it down —", body: "here's a rough four-week shape. We'll adjust as we go.", goalPlan: true },
    { id: 'm5', role: 'user', text: "Add: call dad this weekend" },
    { id: 'm6', role: 'agent', lead: "Got it —", body: "Saturday, no specific time. Want me to nudge you in the morning?", tasks: ['new-dad'] },
  ];
}

// Suggested one-tap prompts
const SUGGESTIONS = [
  "What's due today?",
  "Plan my week",
  "What keeps slipping?",
  "Clear my plate",
];

// Goal-decomposition plan — used inline inside chat
const GOAL_PLAN = {
  title: "Launch the product next month",
  weeks: [
    { label: "Week 1", theme: "Finalize the core", items: ["Freeze scope with Kearney", "Cut the 3 'nice-to-have' flows", "Write the positioning doc"] },
    { label: "Week 2", theme: "Beta with real people", items: ["Invite 12 early users", "Daily 30-min office hours", "Log every piece of feedback"] },
    { label: "Week 3", theme: "Polish & tell the story", items: ["Record the launch video", "Draft the Show HN post", "Get 3 founder quotes"] },
    { label: "Week 4", theme: "Ship it", items: ["Launch Tuesday morning", "Watch the feed, reply to everyone", "Friday: rest."] },
  ],
};

// For-you nudges
const NUDGES = [
  { label: "Stale", title: "Investor update", body: "You've deferred this 3 times. Do it first, or move it to this week.", action: "Do it first" },
  { label: "Piling up", title: "5 unread replies in Inbox", body: "Tuesday gets heavier if you leave these.", action: "Clear inbox" },
  { label: "A quiet moment", title: "You haven't logged a walk since Thursday", body: "It's on the books for today — want me to keep it there?", action: "Keep it" },
];

Object.assign(window, {
  SEED_TASKS, AGENT_LINES, seedConvo, SUGGESTIONS, GOAL_PLAN, NUDGES, dayStr,
});
