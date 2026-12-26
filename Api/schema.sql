CREATE TABLE IF NOT EXISTS Users(
 id INTEGER PRIMARY KEY, login TEXT UNIQUE NOT NULL, hash TEXT NOT NULL, admin INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS Categories(id INTEGER PRIMARY KEY, name TEXT UNIQUE NOT NULL);
CREATE TABLE IF NOT EXISTS Points(id INTEGER PRIMARY KEY, name TEXT UNIQUE NOT NULL, active INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS Products(
 id INTEGER PRIMARY KEY, name TEXT NOT NULL, description TEXT NOT NULL, image TEXT NOT NULL,
 category INTEGER NOT NULL REFERENCES Categories, price INTEGER NOT NULL CHECK(price>0),
 stock INTEGER NOT NULL CHECK(stock>=0), pack INTEGER NOT NULL CHECK(pack>0), active INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS Cart(
 user INTEGER NOT NULL REFERENCES Users, product INTEGER NOT NULL REFERENCES Products, qty INTEGER NOT NULL CHECK(qty>0), PRIMARY KEY(user,product));
CREATE TABLE IF NOT EXISTS Favorites(
 user INTEGER NOT NULL REFERENCES Users, product INTEGER NOT NULL REFERENCES Products, PRIMARY KEY(user,product));
CREATE TABLE IF NOT EXISTS Reviews(
 id INTEGER PRIMARY KEY, user INTEGER NOT NULL REFERENCES Users, product INTEGER NOT NULL REFERENCES Products,
 rating INTEGER NOT NULL CHECK(rating BETWEEN 1 AND 5), body TEXT NOT NULL, UNIQUE(user,product));
CREATE TABLE IF NOT EXISTS Orders(
 id INTEGER PRIMARY KEY, user INTEGER NOT NULL REFERENCES Users, created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
 status TEXT NOT NULL, point INTEGER REFERENCES Points, destination TEXT NOT NULL, total INTEGER NOT NULL CHECK(total>0));
CREATE TABLE IF NOT EXISTS Lines(
 sale INTEGER NOT NULL REFERENCES Orders, product INTEGER NOT NULL REFERENCES Products, title TEXT NOT NULL,
 qty INTEGER NOT NULL CHECK(qty>0), price INTEGER NOT NULL CHECK(price>0), PRIMARY KEY(sale,product));
CREATE INDEX IF NOT EXISTS IX_Orders_user_date ON Orders(user,created DESC,id DESC);
CREATE INDEX IF NOT EXISTS IX_Reviews_product ON Reviews(product);
INSERT OR IGNORE INTO Categories VALUES(1,'Посуда'),(2,'Канцелярия'),(3,'Освещение');
INSERT OR IGNORE INTO Points VALUES(1,'Москва, ул. Лесная, 5',1),(2,'Москва, ул. Тверская, 12',1);
INSERT OR IGNORE INTO Products VALUES
(1,'Кружка «Сирень»','Глазурованная керамика, 330 мл. Подходит для посудомоечной машины.','cup.png',1,45000,12,1,1),
(2,'Блокнот «Мята»','Формат А5, 80 листов в клетку. Металлическая спираль.','book.png',2,30000,8,1,1),
(3,'Карандаши «Коралл»','Набор графитовых карандашей HB в деревянном корпусе.','pens.png',2,15000,15,3,1),
(4,'Лампа «Лимон»','Настольная лампа с поворотным плафоном. Цоколь E14.','lamp.png',3,129000,4,1,1);
