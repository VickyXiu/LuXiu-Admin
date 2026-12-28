import { h, type Component } from 'vue'
import { elementIcon } from './elementIcons'
import OfflineIcon from './OfflineIcon.vue'
import { Globe, packFor } from './offlineIcons'
import { customIcons } from './customIcons'
import AuthProviderIcon, { providerIcons } from '../identity/components/AuthProviderIcon.vue'
import {
  Aim, AlarmClock, Avatar, Bell, Box, Briefcase, Calendar, ChatDotRound, ChatLineRound, Check, CircleCheck,
  Clock, Collection, CollectionTag, Compass, Connection, Cpu, CreditCard, DataAnalysis, DataBoard, DataLine,
  Delete, Document, DocumentChecked, DocumentCopy, Notification, Download, Edit, EditPen, Files, Film, Flag,
  Folder, FolderOpened, FullScreen, Goods, Grid, Guide, Help, Histogram, HomeFilled, House, InfoFilled, Key,
  Link, List, Location, Lock, Management, MapLocation, Menu, Message, MessageBox, Monitor, More, Notebook,
  OfficeBuilding, Operation, Opportunity, Paperclip, Picture, PieChart, Platform, Plus, Position, Postcard,
  Printer, Promotion, Reading, Refresh, Search, Service, SetUp, Setting, Share, ShoppingBag, ShoppingCart,
  Star, StarFilled, Switch, Tickets, Timer, Tools, TrendCharts, Unlock, Upload, User, UserFilled, View,
  Wallet, Warning, ZoomIn, Cloudy, Camera, Van, School, Suitcase,
} from '@element-plus/icons-vue'

// 服务端只传图标名称。不能把任意名称直接作为 Vue 组件或 HTML 标签渲染。
const icons: Readonly<Record<string, Component>> = {
  Grid, Globe, Menu, OfficeBuilding, User, UserFilled, Connection, Lock, Notebook, Setting, Folder, FolderOpened,
  Document, Key, Link, List, Plus, Reading, Monitor, DataAnalysis, DataBoard, Printer, ChatLineRound, Management,
  Compass, Bell, Histogram, Promotion, Tickets, Tools, Aim, AlarmClock, Avatar, Box, Briefcase, Calendar,
  ChatDotRound, Check, CircleCheck, Clock, Collection, CollectionTag, Cpu, CreditCard, DataLine, Delete,
  DocumentChecked, DocumentCopy, Notification, Download, Edit, EditPen, Files, Film, Flag, FullScreen, Goods,
  Guide, Help, HomeFilled, House, InfoFilled, Location, MapLocation, Message, MessageBox, More, Operation,
  Opportunity, Paperclip, Picture, PieChart, Platform, Position, Postcard, Refresh, Search, Service, SetUp,
  Share, ShoppingBag, ShoppingCart, Star, StarFilled, Switch, Timer, TrendCharts, Unlock, Upload, View,
  Wallet, Warning, ZoomIn, Cloudy, Camera, Van, School, Suitcase,
}
export const iconNames = Object.keys(icons)
export function menuIcon(name?: string | null): Component {
  if (!name) return Document
  if (Object.hasOwn(icons, name)) return icons[name]
  if (Object.hasOwn(providerIcons, name)) return () => h(AuthProviderIcon, { type:name })
  if (customIcons.has(name) || packFor(name)) return () => h(OfflineIcon, { name })
  return elementIcon(name)
}
