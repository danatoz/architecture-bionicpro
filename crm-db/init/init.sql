CREATE SCHEMA IF NOT EXISTS public;

CREATE TABLE IF NOT EXISTS public.customers (
    id SERIAL PRIMARY KEY,
    customer_id VARCHAR(50) UNIQUE NOT NULL,
    user_id VARCHAR(50) UNIQUE NOT NULL,
    username VARCHAR(100) NOT NULL,
    email VARCHAR(200) NOT NULL,
    prosthetic_id VARCHAR(50) NOT NULL,
    prosthetic_type VARCHAR(100) NOT NULL,
    region VARCHAR(100) NOT NULL,
    created_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS public.orders (
    id SERIAL PRIMARY KEY,
    order_id VARCHAR(50) UNIQUE NOT NULL,
    customer_id VARCHAR(50) NOT NULL REFERENCES public.customers(customer_id),
    user_id VARCHAR(50) NOT NULL,
    order_date DATE NOT NULL,
    warranty_end DATE NOT NULL,
    amount DECIMAL(10,2) NOT NULL,
    created_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW()
);

INSERT INTO public.customers (customer_id, user_id, username, email, prosthetic_id, prosthetic_type, region) VALUES
('CUST-001', 'user1', 'user1', 'user1@example.com', 'PRO-001', 'Bionic Arm v3', 'Russia'),
('CUST-002', 'user2', 'user2', 'user2@example.com', 'PRO-002', 'Bionic Leg v2', 'Russia'),
('CUST-003', 'prothetic1', 'prothetic1', 'prothetic1@example.com', 'PRO-003', 'Bionic Arm v3 Pro', 'Russia'),
('CUST-004', 'prothetic2', 'prothetic2', 'prothetic2@example.com', 'PRO-004', 'Bionic Hand v1', 'Russia'),
('CUST-005', 'prothetic3', 'prothetic3', 'prothetic3@example.com', 'PRO-005', 'Bionic Arm v3', 'Kazakhstan'),
('CUST-006', 'john.doe', 'john.doe', 'john.doe@foreign.example.com', 'PRO-006', 'Bionic Arm v3', 'Kazakhstan')
ON CONFLICT (customer_id) DO NOTHING;

INSERT INTO public.orders (order_id, customer_id, user_id, order_date, warranty_end, amount) VALUES
('ORD-1001', 'CUST-001', 'user1', '2026-01-15', '2027-01-15', 150000),
('ORD-1002', 'CUST-002', 'user2', '2025-11-20', '2026-11-20', 180000),
('ORD-1003', 'CUST-003', 'prothetic1', '2026-02-10', '2027-02-10', 250000),
('ORD-1004', 'CUST-004', 'prothetic2', '2026-04-01', '2027-04-01', 120000),
('ORD-1005', 'CUST-005', 'prothetic3', '2025-12-28', '2026-12-28', 150000),
('ORD-1006', 'CUST-006', 'john.doe', '2026-03-05', '2027-03-05', 155000)
ON CONFLICT (order_id) DO NOTHING;
