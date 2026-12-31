import { h, type Component } from 'vue'
import OfflineIcon from './OfflineIcon.vue'
import { Globe, packFor } from './offlineIcons'
import { customIcons } from './customIcons'
import AuthProviderIcon, { providerIcons } from '../../modules/tenancy/components/AuthProviderIcon.vue'
import {
  AddIcon, AlarmIcon, AppIcon, AttachIcon, BookIcon, BookOpenIcon,
  BookmarkIcon, BrowseIcon, BrushIcon, BuildingIcon, CalendarIcon, CameraIcon,
  CardIcon, CartIcon, ChartAnalyticsIcon, ChartBarIcon, ChartLineIcon,
  ChartPieIcon, ChatBubbleIcon, ChatIcon, CheckCircleIcon, CheckIcon,
  CloudIcon, CompassIcon, ControlPlatformIcon, CpuIcon, CreditcardIcon,
  DashboardIcon, DeleteIcon, DesktopIcon, DownloadIcon, Edit1Icon,
  EditIcon, EducationIcon, EllipsisIcon, ErrorCircleIcon, FileCopyIcon,
  FileSafetyIcon, SystemLogIcon, TranslateIcon,
  FileIcon, FilmIcon, FlagIcon, FocusIcon, FolderIcon,
  FolderOpenIcon, FullscreenIcon, HelpCircleIcon, HomeFilledIcon, HomeIcon,
  ImageIcon, InfoCircleFilledIcon, KeyIcon, LayersIcon, LightbulbIcon,
  LinkIcon, LocationIcon, LockOffIcon, LockOnIcon, MailIcon,
  MapLocationIcon, MapNavigationIcon, MenuIcon, NotificationIcon, PrintIcon,
  RefreshIcon, SealIcon, SearchIcon, SendIcon, ServerIcon, ServiceIcon,
  SettingIcon, ShareIcon, ShopIcon, StarFilledIcon, StarIcon,
  SwapIcon, SystemSettingIcon, TagIcon, TaskCheckedIcon, TicketIcon, TimeIcon,
  ToolsIcon, TreeRoundDotIcon, TreeSquareDotIcon, TrendingUpIcon, UploadIcon,
  UserCircleIcon, UserFilledIcon, UsergroupIcon, UserIcon, UserSafetyIcon,
  VehicleIcon, ViewListIcon, ViewModuleIcon, WalletIcon, WorkIcon, ZoomInIcon,
} from 'tdesign-icons-vue-next'

// 服务端只传图标名称。不能把任意名称直接作为 Vue 组件或 HTML 标签渲染。
const icons: Readonly<Record<string, Component>> = {
  Grid: ViewModuleIcon, Globe, Menu: MenuIcon,
  OfficeBuilding: BuildingIcon, User: UserIcon, UserFilled: UserFilledIcon,
  TreeSquareDot: TreeSquareDotIcon, UserSafety: UserSafetyIcon, Usergroup: UsergroupIcon,
  Connection: TreeRoundDotIcon, Lock: LockOnIcon, Notebook: BookIcon,
  Stamp: SealIcon, Brush: BrushIcon, PriceTag: TagIcon,
  Translate: TranslateIcon, FileSafety: FileSafetyIcon, SystemLog: SystemLogIcon,
  Setting: SettingIcon, Folder: FolderIcon, FolderOpened: FolderOpenIcon,
  Document: FileIcon, Key: KeyIcon, Link: LinkIcon,
  List: ViewListIcon, Plus: AddIcon, Reading: BookOpenIcon,
  Monitor: DesktopIcon, DataAnalysis: ChartAnalyticsIcon, DataBoard: DashboardIcon,
  Printer: PrintIcon, ChatLineRound: ChatIcon, Management: SystemSettingIcon,
  Compass: CompassIcon, Bell: NotificationIcon, Histogram: ChartBarIcon,
  Promotion: SendIcon, Tickets: TicketIcon, Tools: ToolsIcon,
  Aim: FocusIcon, AlarmClock: AlarmIcon, Avatar: UserCircleIcon,
  Box: LayersIcon, Briefcase: WorkIcon, Calendar: CalendarIcon,
  ChatDotRound: ChatBubbleIcon, Check: CheckIcon, CircleCheck: CheckCircleIcon,
  Clock: TimeIcon, Collection: BookIcon, CollectionTag: BookmarkIcon,
  Cpu: CpuIcon, CreditCard: CreditcardIcon, DataLine: ChartLineIcon,
  Delete: DeleteIcon, DocumentChecked: TaskCheckedIcon, DocumentCopy: FileCopyIcon,
  Notification: NotificationIcon, Download: DownloadIcon, Edit: EditIcon,
  EditPen: Edit1Icon, Files: FileCopyIcon, Film: FilmIcon,
  Flag: FlagIcon, FullScreen: FullscreenIcon, Goods: ShopIcon,
  Guide: MapNavigationIcon, Help: HelpCircleIcon, HomeFilled: HomeFilledIcon,
  House: HomeIcon, InfoFilled: InfoCircleFilledIcon, Location: LocationIcon,
  MapLocation: MapLocationIcon, Message: MailIcon, MessageBox: ChatBubbleIcon,
  More: EllipsisIcon, Operation: ControlPlatformIcon, Opportunity: LightbulbIcon,
  Paperclip: AttachIcon, Picture: ImageIcon, PieChart: ChartPieIcon,
  Platform: ServerIcon, Position: LocationIcon, Postcard: CardIcon,
  Refresh: RefreshIcon, Search: SearchIcon, Service: ServiceIcon,
  SetUp: ToolsIcon, Share: ShareIcon, ShoppingBag: ShopIcon,
  ShoppingCart: CartIcon, Star: StarIcon, StarFilled: StarFilledIcon,
  Switch: SwapIcon, Timer: TimeIcon, TrendCharts: TrendingUpIcon,
  Unlock: LockOffIcon, Upload: UploadIcon, View: BrowseIcon,
  Wallet: WalletIcon, Warning: ErrorCircleIcon, ZoomIn: ZoomInIcon,
  Cloudy: CloudIcon, Camera: CameraIcon, Van: VehicleIcon,
  School: EducationIcon, Suitcase: WorkIcon,
}
export const iconNames = Object.keys(icons)
const dynamicIcons = new Map<string, Component>()
export function menuIcon(name?: string | null): Component {
  if (!name) return AppIcon
  if (Object.hasOwn(icons, name)) return icons[name]
  const cached = dynamicIcons.get(name)
  if (cached) return cached
  const component = Object.hasOwn(providerIcons, name) ? () => h(AuthProviderIcon, { type:name })
    : customIcons.has(name) || packFor(name) ? () => h(OfflineIcon, { name }) : undefined
  if (component) {
    dynamicIcons.set(name, component)
    return component
  }
  return FileIcon
}
