// 本地模拟 Discuz! 手机版接口 (api/mobile/index.php version=4) —— 用于端到端验证
// 用法: node tools/mock-discuz-api.js [port]
const http = require('http');
const url = require('url');

const port = Number(process.argv[2] || 8099);

const now = Math.floor(Date.now() / 1000);

// 1x1 蓝色 PNG
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==',
  'base64');

function forumList() {
  return [
    { fid: '1', name: '站点事务', type: 'group', fup: '0', threads: '12', posts: '120', todayposts: '3' },
    { fid: '2', name: '公告板', type: 'forum', fup: '1', threads: '12', posts: '60', todayposts: '1',
      description: '站点公告与规则' },
    { fid: '3', name: '新手提问', type: 'forum', fup: '1', threads: '30', posts: '300', todayposts: '2' },
    { fid: '4', name: '技术交流', type: 'group', fup: '0', threads: '56', posts: '560', todayposts: '9' },
    { fid: '5', name: 'Windows 讨论', type: 'forum', fup: '4', threads: '40', posts: '400', todayposts: '6' },
    { fid: '6', name: 'Win11 专区', type: 'sub', fup: '5', threads: '20', posts: '200', todayposts: '4' },
    { fid: '7', name: '软件分享', type: 'forum', fup: '4', threads: '16', posts: '160', todayposts: '3' }
  ];
}

function makeThreads(fid, page) {
  const rows = [];
  const base = (page - 1) * 20;
  for (let i = 0; i < 20; i++) {
    const n = base + i + 1;
    rows.push({
      tid: String(fid * 100 + n),
      subject: '【模拟数据】第 ' + n + ' 号主题：论坛助手客户端阅读测试 ' + '一二三四五六七八九十'.slice(0, (n % 10) + 1),
      author: '会员' + ((n % 7) + 1),
      authorid: String(100 + (n % 7)),
      replies: String(n * 3),
      views: String(n * 37),
      dateline: String(now - n * 3600),
      lastpost: String(now - n * 60),
      displayorder: n <= 2 ? '1' : '0',
      digest: (n % 11 === 0) ? '1' : '0'
    });
  }
  return rows;
}

function makePosts(page) {
  const p1 =
    '<p>这是<strong>楼主正文</strong>，用于验证 WebView 排版效果。</p>' +
    '<blockquote>这是一段引用：Discuz 手机接口返回 BBCode 转换后的 HTML。</blockquote>' +
    '<p>下面是一张图片：</p>' +
    '<img src="/img.png" alt="test" />' +
    '<p>这是一个站内链接：<a href="forum.php?mod=viewthread&tid=202">另一个主题</a>，' +
    '以及一个<a href="https://example.com/">外部链接</a>。</p>' +
    '<pre>console.log("code block");</pre>';
  const reply =
    '<p>这是回复楼层，包含<b>加粗</b>、<i>斜体</i>与<a href="forum.php?mod=forumdisplay&fid=5">板块链接</a>。</p>' +
    '<p>中文排版、标点、English mixed in one paragraph —— 排版应该清晰易读。</p>';
  const posts = [];
  if (page === 1) {
    posts.push({ pid: 'p1', author: '楼主甲', authorid: '100', dateline: String(now - 7200), message: p1, subject: '', first: '1' });
  }
  for (let i = 0; i < 9; i++) {
    posts.push({
      pid: 'p' + page + '_' + i,
      author: '会员' + ((i % 7) + 1),
      authorid: String(100 + i),
      dateline: String(now - (10 - i) * 600),
      message: reply,
      subject: '',
      first: '0'
    });
  }
  return posts;
}

const server = http.createServer((req, res) => {
  const u = url.parse(req.url, true);
  const q = u.query;
  console.log(new Date().toISOString() + ' ' + (req.headers.host || '?') + ' ' + req.url);
  let body = '';

  if (u.pathname === '/img.png') {
    res.writeHead(200, { 'Content-Type': 'image/png', 'Content-Length': png.length });
    res.end(png);
    return;
  }

  if (u.pathname !== '/api/mobile/index.php') {
    res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('not found');
    return;
  }

  let vars = {};
  let message = null;

  switch (q.module) {
    case 'forumindex':
      vars = {
        member_uid: state.uid,
        member_username: state.uid !== '0' ? 'tester' : '',
        formhash: 'mockhash123',
        groupid: state.uid !== '0' ? 'member' : 'guest',
        forumlist: forumList()
      };
      break;
    case 'forumdisplay': {
      const page = parseInt(q.page || '1', 10);
      vars = {
        forum: { fid: q.fid, name: '板块 ' + q.fid + '（模拟）', threads: '1234' },
        tpp: '20',
        forum_threadlist: page <= 3 ? makeThreads(Number(q.fid || 1), page) : []
      };
      break;
    }
    case 'viewthread': {
      const page = parseInt(q.page || '1', 10);
      vars = {
        thread: { tid: q.tid, subject: '模拟主题：验证帖子排版与分页', replies: '25', views: '948',
                  author: '楼主甲', dateline: String(now - 7200) },
        forum: { fid: '5', name: 'Windows 讨论' },
        ppp: '10',
        postlist: makePosts(page),
        formhash: 'mockhash123'
      };
      break;
    }
    case 'login':
      message = { messageval: 'login_succeed', messagestr: '欢迎回来，tester（模拟登录成功）' };
      vars = { member_uid: '1000', member_username: 'tester', formhash: 'mockhash123', groupid: 'member' };
      state.uid = '1000';
      res.setHeader('Set-Cookie', 'auth=mockauthvalue; path=/; expires=Wed, 09 Jun 2027 10:18:14 GMT');
      break;
    case 'logout':
      message = { messageval: 'logout_succeed', messagestr: '已退出（模拟）' };
      vars = { member_uid: '0', member_username: '' };
      state.uid = '0';
      break;
    case 'profile':
      vars = {
        space: { uid: '1000', username: 'tester', avatar: '', grouptitle: '正式会员',
                 credits: '888', posts: '123' },
        newpmcount: '2'
      };
      break;
    case 'checknewpm':
      vars = { newpmcount: '2' };
      break;
    case 'sendreply':
      message = { messageval: 'post_reply_succeed', messagestr: '回复发布成功（模拟）' };
      vars = { formhash: 'mockhash123' };
      break;
    case 'newthread':
      message = { messageval: 'post_newthread_succeed', messagestr: '主题发布成功（模拟）' };
      vars = { formhash: 'mockhash123' };
      break;
    default:
      message = { messageval: 'module_not_exists', messagestr: '模块不存在' };
      break;
  }

  const payload = { Version: '4', Charset: 'utf-8' };
  if (message) { payload.Message = message; }
  payload.Variables = vars;
  body = JSON.stringify(payload);
  res.writeHead(200, {
    'Content-Type': 'text/html; charset=utf-8',
    'Content-Length': Buffer.byteLength(body),
    'Connection': 'close'
  });
  res.end(body);
});

const state = { uid: '0' };
server.listen(port, '0.0.0.0', () => console.log('mock discuz api on :' + port));
