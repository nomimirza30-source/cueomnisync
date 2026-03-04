import { useEffect } from 'react';
import { db } from '../db/schema';
import axios from 'axios';

const API_URL = import.meta.env.VITE_API_URL || 'http://localhost:5000/api';

export const useOfflineSync = () => {
    useEffect(() => {
        const syncData = async () => {
            if (!navigator.onLine) return;

            // Sync Sessions
            const unsyncedSessions = await db.sessions.where('isSynced').equals(0).toArray();
            if (unsyncedSessions.length > 0) {
                try {
                    const response = await axios.post(`${API_URL}/sync/sessions`, unsyncedSessions);
                    await db.sessions.bulkUpdate(response.data.syncedIds.map((id: string) => ({ key: id, changes: { isSynced: 1 } })));
                } catch (e) { console.error('Session sync failed', e); }
            }

            // Sync Customers
            const unsyncedCustomers = await db.customers.where('isSynced').equals(0).toArray();
            if (unsyncedCustomers.length > 0) {
                try {
                    const response = await axios.post(`${API_URL}/sync/customers`, unsyncedCustomers);
                    await db.customers.bulkUpdate(response.data.syncedIds.map((id: string) => ({ key: id, changes: { isSynced: 1 } })));
                } catch (e) { console.error('Customer sync failed', e); }
            }

            // Sync Reservations
            const unsyncedReservations = await db.reservations.where('isSynced').equals(0).toArray();
            if (unsyncedReservations.length > 0) {
                try {
                    const response = await axios.post(`${API_URL}/sync/reservations`, unsyncedReservations);
                    await db.reservations.bulkUpdate(response.data.syncedIds.map((id: string) => ({ key: id, changes: { isSynced: 1 } })));
                } catch (e) { console.error('Reservation sync failed', e); }
            }
        };

        window.addEventListener('online', syncData);
        const interval = setInterval(syncData, 30000); // Try every 30s

        return () => {
            window.removeEventListener('online', syncData);
            clearInterval(interval);
        };
    }, []);
};
