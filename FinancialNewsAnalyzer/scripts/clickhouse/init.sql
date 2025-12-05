-- Создание базы данных
CREATE DATABASE IF NOT EXISTS financial_data;

USE financial_data;

-- Таблица для новостей
CREATE TABLE IF NOT EXISTS news_articles
(
    id String,
    title String,
    summary String,
    content String,
    source String,
    url String,
    published_at DateTime64(3),
    symbols Array(String),
    category String,
    sentiment_score Float64,
    embedding Array(Float32),
    created_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
ORDER BY (published_at, symbols)
PARTITION BY toYYYYMM(published_at);

-- Таблица для котировок
CREATE TABLE IF NOT EXISTS market_data
(
    symbol String,
    timestamp DateTime64(3),
    open Float64,
    high Float64,
    low Float64,
    close Float64,
    volume Float64,
    source String,
    created_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
ORDER BY (symbol, timestamp)
PARTITION BY toYYYYMM(timestamp);

-- Таблица для метрик новостей
CREATE TABLE IF NOT EXISTS news_metrics
(
    symbol String,
    date Date,
    news_count Int32,
    avg_sentiment Float64,
    positive_news_count Int32,
    negative_news_count Int32,
    neutral_news_count Int32,
    created_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
ORDER BY (symbol, date)
PARTITION BY toYYYYMM(date);