// icons.jsx — minimal inline SVG icon set used throughout the app
// All use currentColor and inherit size via `size` prop.

const Icon = ({ path, size = 18, strokeWidth = 1.6, fill = false, children }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill={fill ? 'currentColor' : 'none'}
    stroke="currentColor" strokeWidth={strokeWidth} strokeLinecap="round" strokeLinejoin="round">
    {children || <path d={path} />}
  </svg>
);

const IconSend = ({size}) => <Icon size={size}><path d="M4 12l16-8-6 18-3-8-7-2z"/></Icon>;
const IconMic = ({size}) => <Icon size={size}><rect x="9" y="3" width="6" height="12" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/></Icon>;
const IconPlus = ({size}) => <Icon size={size}><path d="M12 5v14M5 12h14"/></Icon>;
const IconChat = ({size}) => <Icon size={size}><path d="M4 5h16v11H9l-5 4V5z"/></Icon>;
const IconList = ({size}) => <Icon size={size}><path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/></Icon>;
const IconCalendar = ({size}) => <Icon size={size}><rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/></Icon>;
const IconSpark = ({size}) => <Icon size={size}><path d="M12 3l2 6 6 2-6 2-2 6-2-6-6-2 6-2z"/></Icon>;
const IconCheck = ({size}) => <Icon size={size} strokeWidth={2.2}><path d="M5 12l4 4 10-10"/></Icon>;
const IconX = ({size}) => <Icon size={size}><path d="M6 6l12 12M18 6l-12 12"/></Icon>;
const IconClock = ({size}) => <Icon size={size}><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></Icon>;
const IconFlag = ({size}) => <Icon size={size}><path d="M5 21V4h12l-2 4 2 4H5"/></Icon>;
const IconArrow = ({size}) => <Icon size={size}><path d="M5 12h14M13 5l7 7-7 7"/></Icon>;
const IconChevron = ({size}) => <Icon size={size}><path d="M9 6l6 6-6 6"/></Icon>;
const IconSearch = ({size}) => <Icon size={size}><circle cx="11" cy="11" r="7"/><path d="M21 21l-5-5"/></Icon>;
const IconSettings = ({size}) => <Icon size={size}><circle cx="12" cy="12" r="3"/><path d="M19 12a7 7 0 0 0-.1-1.2l2-1.6-2-3.4-2.4.9a7 7 0 0 0-2-1.2L14 3h-4l-.5 2.5a7 7 0 0 0-2 1.2L5 5.8 3 9.2l2 1.6A7 7 0 0 0 5 12c0 .4 0 .8.1 1.2l-2 1.6 2 3.4 2.4-.9a7 7 0 0 0 2 1.2L10 21h4l.5-2.5a7 7 0 0 0 2-1.2l2.5.9 2-3.4-2-1.6c.1-.4.1-.8.1-1.2z"/></Icon>;
const IconInbox = ({size}) => <Icon size={size}><path d="M3 13h5l2 3h4l2-3h5M3 13l3-8h12l3 8v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-6z"/></Icon>;
const IconBell = ({size}) => <Icon size={size}><path d="M6 8a6 6 0 0 1 12 0c0 6 3 8 3 8H3s3-2 3-8M10 21a2 2 0 0 0 4 0"/></Icon>;
const IconTarget = ({size}) => <Icon size={size}><circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="5"/><circle cx="12" cy="12" r="1"/></Icon>;
const IconRefresh = ({size}) => <Icon size={size}><path d="M3 12a9 9 0 0 1 15-6.7L21 8M21 3v5h-5M21 12a9 9 0 0 1-15 6.7L3 16M3 21v-5h5"/></Icon>;
const IconMoon = ({size}) => <Icon size={size}><path d="M21 13A9 9 0 1 1 11 3a7 7 0 0 0 10 10z"/></Icon>;
const IconSun = ({size}) => <Icon size={size}><circle cx="12" cy="12" r="4"/><path d="M12 3v2M12 19v2M5.6 5.6l1.4 1.4M17 17l1.4 1.4M3 12h2M19 12h2M5.6 18.4l1.4-1.4M17 7l1.4-1.4"/></Icon>;
const IconMail = ({size}) => <Icon size={size}><rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 7l9 6 9-6"/></Icon>;
const IconSlack = ({size}) => <Icon size={size}><rect x="3" y="10" width="8" height="4" rx="2"/><rect x="10" y="3" width="4" height="8" rx="2"/><rect x="13" y="10" width="8" height="4" rx="2"/><rect x="10" y="13" width="4" height="8" rx="2"/></Icon>;
const IconPhone = ({size}) => <Icon size={size}><path d="M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2z"/></Icon>;

Object.assign(window, {
  Icon, IconSend, IconMic, IconPlus, IconChat, IconList, IconCalendar, IconSpark,
  IconCheck, IconX, IconClock, IconFlag, IconArrow, IconChevron, IconSearch,
  IconSettings, IconInbox, IconBell, IconTarget, IconRefresh, IconMoon, IconSun,
  IconMail, IconSlack, IconPhone,
});
